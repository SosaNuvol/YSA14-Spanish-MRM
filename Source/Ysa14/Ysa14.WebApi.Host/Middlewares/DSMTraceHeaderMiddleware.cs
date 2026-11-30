using Ysa14.WebApi.Host.Extensions;

namespace Ysa14.WebApi.Host.Middlewares;

/// <summary>
/// Middleware to capture and propagate DSM trace headers.
/// Captures Api-Trace-Id and Idempotency-Key-Id headers for distributed tracing.
/// </summary>
public class DSMTraceHeaderMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<DSMTraceHeaderMiddleware> _logger;

    public DSMTraceHeaderMiddleware(
        RequestDelegate next,
        ILogger<DSMTraceHeaderMiddleware> logger)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Extract trace headers. A client-supplied trace id is kept only when it is safe to write to logs
        // and headers; otherwise a new one is generated.
        var apiTraceId = context.Request.Headers[ApiTraceIdExtensions.HeaderName].FirstOrDefault();
        var idempotencyKeyId = context.Request.Headers["Idempotency-Key-Id"].FirstOrDefault();

        if (!ApiTraceIdExtensions.IsValidTraceId(apiTraceId))
        {
            apiTraceId = Guid.NewGuid().ToString();
            _logger.LogDebug("Generated Api-Trace-Id: {ApiTraceId}", apiTraceId);
        }

        // Store in HttpContext for access by controllers/facades
        context.Items[ApiTraceIdExtensions.HeaderName] = apiTraceId;
        context.Items["Idempotency-Key-Id"] = idempotencyKeyId;

        // Add to response headers for client tracking. Set again just before the response starts, because an
        // error handler that clears the response (UnhandledExceptionMiddleware) also clears its headers.
        SetResponseHeaders(context.Response, apiTraceId, idempotencyKeyId);
        context.Response.OnStarting(() =>
        {
            SetResponseHeaders(context.Response, apiTraceId, idempotencyKeyId);
            return Task.CompletedTask;
        });

        _logger.LogInformation(
            "Request starting: {Method} {Path} TraceId={TraceId} IdempotencyKey={IdempotencyKey}",
            context.Request.Method,
            context.Request.Path,
            apiTraceId,
            idempotencyKeyId ?? "none");

        await _next(context);
    }

    private static void SetResponseHeaders(HttpResponse response, string apiTraceId, string? idempotencyKeyId)
    {
        response.Headers[ApiTraceIdExtensions.HeaderName] = apiTraceId;
        if (!string.IsNullOrEmpty(idempotencyKeyId))
            response.Headers["Idempotency-Key-Id"] = idempotencyKeyId;
    }
}

/// <summary>
/// Extension method to add DSM trace header middleware to the pipeline.
/// </summary>
public static class DSMTraceHeaderMiddlewareExtensions
{
    public static IApplicationBuilder UseDSMTraceHeaders(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<DSMTraceHeaderMiddleware>();
    }
}
