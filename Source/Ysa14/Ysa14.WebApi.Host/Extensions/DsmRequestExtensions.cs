using System.Runtime.CompilerServices;
using NVL9.DSM.Core;
using Ysa14.Business.Dsm;

namespace Ysa14.WebApi.Host.Extensions;

/// <summary>Starts the DSM envelope of a controller action (the root of a request's DSM call graph).</summary>
public static class DsmRequestExtensions
{
    /// <summary>
    /// Starts the calling action's envelope with the request's Api-Trace-Id and Idempotency-Key-Id (set by
    /// <c>DSMTraceHeaderMiddleware</c>, which generates a trace id when the client sends none) and prints it
    /// once. Facade envelopes started under it inherit the trace id and point to it as their parent.
    /// </summary>
    public static DSMEnvelope<T> BeginDsm<T>(
        this HttpContext httpContext,
        string className,
        [CallerMemberName] string callerMemberName = "",
        [CallerFilePath] string callerFilePath = "",
        [CallerLineNumber] int callerLineNumber = 0) =>
        DsmFlow.Begin<T>(
            className,
            httpContext.GetApiTraceId() ?? httpContext.Request.Headers[ApiTraceIdExtensions.HeaderName].FirstOrDefault(),
            httpContext.Items["Idempotency-Key-Id"] as string ?? httpContext.Request.Headers["Idempotency-Key-Id"].FirstOrDefault(),
            callerMemberName, callerFilePath, callerLineNumber);
}
