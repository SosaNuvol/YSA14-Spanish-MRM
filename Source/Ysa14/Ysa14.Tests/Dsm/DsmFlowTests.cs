using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Codes;
using Ysa14.Business.Dsm;
using Ysa14.WebApi.Host.Logging;
using Xunit;

namespace Ysa14.Tests.Dsm;

public class DsmFlowTests
{
    private static async Task<DSMEnvelope<int>> ChildAsync(bool succeed)
    {
        await Task.Yield();
        var envelope = DsmFlow.Begin<int>(nameof(DsmFlowTests));
        return succeed
            ? envelope.Succeed(42)
            : envelope.Fail(DSMEnvelopeCodeEnum.API_APPVLD_02010, "Child found nothing");
    }

    [Fact]
    public async Task Begin_LinksCalleeToCallerAndInheritsTraceIds()
    {
        var parent = DsmFlow.Begin<string>(nameof(DsmFlowTests), "trace-1", "key-1");

        var child = await ChildAsync(succeed: true);

        Assert.Equal(parent.RootEnvelopID, child.ParentEnvelopID);
        Assert.Equal("trace-1", child.ApiTraceId);
        Assert.Equal("key-1", child.IdempotencyKeyId);
        Assert.Same(parent, DsmFlow.Current); // the callee's envelope does not leak into the caller
        parent.Succeed("done");
    }

    [Fact]
    public void Finishing_HandsCurrentBackToTheCaller_InSynchronousCode()
    {
        var parent = DsmFlow.Begin<string>(nameof(DsmFlowTests));
        var child = DsmFlow.Begin<int>(nameof(DsmFlowTests));
        Assert.Same(child, DsmFlow.Current);

        child.Succeed(1);

        Assert.Same(parent, DsmFlow.Current);
        parent.Succeed("done");
    }

    [Fact]
    public void Outcomes_SetTheExpectedCodes()
    {
        Assert.True(DsmFlow.Begin<int>("T").Succeed(1).IsSuccessful());
        Assert.Equal((int)DSMEnvelopeCodeEnum.API_APPVLD_02010,
            DsmFlow.Begin<int>("T").Fail(DSMEnvelopeCodeEnum.API_APPVLD_02010, "none").Code.Code);
        Assert.Equal((int)DSMEnvelopeCodeEnum.API_APPVLD_02020, DsmFlow.Begin<int>("T").Invalid("Name", "required").Code.Code);
        Assert.Equal((int)DSMEnvelopeCodeEnum.API_APPVLD_02000,
            DsmFlow.Begin<int>("T").Error(new InvalidOperationException("boom")).Code.Code);
    }

    [Fact]
    public async Task FailWith_TakesTheCalleesOutcome()
    {
        var parent = DsmFlow.Begin<string>(nameof(DsmFlowTests));
        var child = await ChildAsync(succeed: false);

        parent.FailWith(child);

        Assert.Equal((int)DSMEnvelopeCodeEnum.API_APPVLD_02010, parent.Code.Code);
        Assert.Equal("Child found nothing", parent.DTOMessage);
    }

    [Fact]
    public void FailWith_CarriesValidationErrors()
    {
        var parent = DsmFlow.Begin<string>(nameof(DsmFlowTests));
        var child = DsmFlow.Begin<int>(nameof(DsmFlowTests)).Invalid("Email", "Email is required");

        parent.FailWith(child);

        Assert.True(parent.HasValidationErrors());
        Assert.Equal(["Email is required"], parent.ValidationErrors!["Email"]);
    }

    [Fact]
    public async Task ValueOrThrow_ReturnsTheValueOrCarriesTheFailure()
    {
        Assert.Equal(42, (await ChildAsync(succeed: true)).ValueOrThrow());

        var failed = await ChildAsync(succeed: false);
        var exception = Assert.Throws<DsmChildFailedException>(() => failed.ValueOrThrow());
        var parent = DsmFlow.Begin<string>(nameof(DsmFlowTests)).FailWith(exception);
        Assert.Equal((int)DSMEnvelopeCodeEnum.API_APPVLD_02010, parent.Code.Code);
    }

    [Fact]
    public async Task AuditMiddleware_WarnsAboutUnfinishedAndTwiceFinishedEnvelopes()
    {
        var context = new DefaultHttpContext();
        static DsmEnvelopeRecord Envelope(string id, string code, string method) => new(
            new Dictionary<string, string> { ["UniqueIEID"] = id, ["Code"] = code, ["ClassName"] = "C", ["Method"] = method },
            []);
        DsmEnvelopeAudit.Record(context, Envelope("1", "GEN-COMMON-00001", "Finished"));
        DsmEnvelopeAudit.Record(context, Envelope("1", "GEN-COMMON-00000", "Finished"));
        DsmEnvelopeAudit.Record(context, Envelope("2", "GEN-COMMON-00001", "NeverEnded"));
        DsmEnvelopeAudit.Record(context, Envelope("3", "GEN-COMMON-00000", "EndedTwice"));
        DsmEnvelopeAudit.Record(context, Envelope("3", "API-APPVLD-02000", "EndedTwice"));

        var logs = new ListLoggerProvider();
        using var factory = LoggerFactory.Create(b => b.AddProvider(logs));
        await new DsmEnvelopeAuditMiddleware(_ => Task.CompletedTask, factory).InvokeAsync(context);

        Assert.Equal(2, logs.Messages.Count);
        Assert.Contains(logs.Messages, m => m.Contains("C.NeverEnded") && m.Contains("never ended"));
        Assert.Contains(logs.Messages, m => m.Contains("C.EndedTwice") && m.Contains("2 outcomes"));
    }

    private sealed class ListLoggerProvider : ILoggerProvider
    {
        public List<string> Messages { get; } = [];
        public ILogger CreateLogger(string categoryName) => new ListLogger(Messages);
        public void Dispose() { }

        private sealed class ListLogger(List<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) => messages.Add(formatter(state, exception));
        }
    }
}
