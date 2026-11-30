using System.Collections.Concurrent;

namespace Ysa14.WebApi.Host.Logging;

/// <summary>
/// Checks the DSM rule that every envelope ends with exactly one outcome before its method exits.
/// Each printed envelope is recorded against the request that printed it; when the request ends,
/// <see cref="DsmEnvelopeAuditMiddleware"/> logs a warning (logger <c>DSM.Audit</c>, application log only)
/// for every envelope still at GEN-COMMON-00001 and every envelope that printed more than one outcome.
/// </summary>
public static class DsmEnvelopeAudit
{
    private const string ItemKey = "Ysa14.DsmEnvelopeAudit";
    private const string InitialCode = "GEN-COMMON-00001";

    // AsyncLocal-backed, so it finds the request from wherever DSM printed on the request's call path.
    private static readonly HttpContextAccessor Accessor = new();

    /// <summary>What was seen of one envelope during a request.</summary>
    public sealed class Entry(string className, string method)
    {
        /// <summary>The class that owns the envelope.</summary>
        public string ClassName { get; } = className;

        /// <summary>The method that owns the envelope.</summary>
        public string Method { get; } = method;

        /// <summary>How many times the envelope printed an outcome (anything but GEN-COMMON-00001).</summary>
        public int Outcomes;
    }

    /// <summary>Records one printed envelope against the current request, if there is one.</summary>
    public static void Record(DsmEnvelopeRecord record) => Record(Accessor.HttpContext, record);

    /// <summary>Records one printed envelope against <paramref name="httpContext"/>.</summary>
    public static void Record(HttpContext? httpContext, DsmEnvelopeRecord record)
    {
        if (httpContext is null || !record.Fields.TryGetValue("UniqueIEID", out var id) || string.IsNullOrEmpty(id))
            return;

        var entries = (ConcurrentDictionary<string, Entry>)httpContext.Items.GetOrAdd(
            ItemKey, () => new ConcurrentDictionary<string, Entry>())!;
        var entry = entries.GetOrAdd(id, _ => new Entry(
            record.Fields.GetValueOrDefault("ClassName", "?"), record.Fields.GetValueOrDefault("Method", "?")));
        if (!string.Equals(record.Code, InitialCode, StringComparison.OrdinalIgnoreCase))
            Interlocked.Increment(ref entry.Outcomes);
    }

    /// <summary>The envelopes recorded for <paramref name="httpContext"/>, keyed by UniqueIEID.</summary>
    public static IReadOnlyDictionary<string, Entry> For(HttpContext httpContext) =>
        httpContext.Items.TryGetValue(ItemKey, out var value) && value is ConcurrentDictionary<string, Entry> entries
            ? entries
            : new Dictionary<string, Entry>();

    private static object? GetOrAdd(this IDictionary<object, object?> items, string key, Func<object> create)
    {
        lock (items)
        {
            if (!items.TryGetValue(key, out var value) || value is null)
                items[key] = value = create();
            return value;
        }
    }
}

/// <summary>Logs a warning for every DSM envelope a request left unfinished or finished more than once.</summary>
public sealed class DsmEnvelopeAuditMiddleware(RequestDelegate next, ILoggerFactory loggerFactory)
{
    private readonly ILogger _logger = loggerFactory.CreateLogger("DSM.Audit");

    /// <summary>Runs the request, then checks its envelopes.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        finally
        {
            foreach (var (id, entry) in DsmEnvelopeAudit.For(context))
            {
                if (entry.Outcomes == 0)
                    _logger.LogWarning(
                        "DSM envelope {ClassName}.{Method} ({UniqueIEID}) never ended: no Succeed, Fail, Invalid, Error or FailWith before its method exited.",
                        entry.ClassName, entry.Method, id);
                else if (entry.Outcomes > 1)
                    _logger.LogWarning(
                        "DSM envelope {ClassName}.{Method} ({UniqueIEID}) printed {Outcomes} outcomes; a pure function ends exactly once.",
                        entry.ClassName, entry.Method, id, entry.Outcomes);
            }
        }
    }
}
