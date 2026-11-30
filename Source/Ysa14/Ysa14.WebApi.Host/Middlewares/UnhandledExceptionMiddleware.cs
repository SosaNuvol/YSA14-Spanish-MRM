using System.Text.Json;
using Ysa14.Business.Dsm;
using Ysa14.Business.Models;
using Ysa14.WebApi.Host.Extensions;

namespace Ysa14.WebApi.Host.Middlewares;

/// <summary>
/// Turns an exception that escaped a controller into a 500 DSM envelope that carries the request's
/// Api-Trace-Id, instead of an empty 500. The exception is logged with its stack trace (the log line has
/// <c>trace=</c> the same id) and printed as a DSM envelope, so the id staff see finds it in the logs.
/// Runs inside <see cref="DSMTraceHeaderMiddleware"/>, which sets the id.
/// </summary>
public sealed class UnhandledExceptionMiddleware(RequestDelegate next, ILogger<UnhandledExceptionMiddleware> logger)
{
    /// <summary>The message staff see; the exception's own text stays in the logs.</summary>
    public const string ClientMessage = "An unexpected error occurred. Please try again later.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Runs the request and answers with an error envelope if it throws.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client went away; there is nobody to answer.
        }
        catch (Exception ex)
        {
            var traceId = context.GetApiTraceId();
            logger.LogError(ex, "Unhandled exception for {Method} {Path} (Api-Trace-Id {ApiTraceId})",
                context.Request.Method, context.Request.Path, traceId);

            if (context.Response.HasStarted) throw;

            var envelope = context.BeginDsm<object>(nameof(UnhandledExceptionMiddleware));
            envelope.Error(ex);
            var dto = envelope.ToDto(ClientMessage);
            dto.ApiTraceId ??= traceId;

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsync(JsonSerializer.Serialize(dto, JsonOptions));
        }
    }
}
