using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Ysa14.Business.Models;
using Ysa14.WebApi.Host.Extensions;

namespace Ysa14.WebApi.Host.Filters;

/// <summary>
/// Makes every controller response carry the request's Api-Trace-Id (the error id staff report) and logs
/// every error response once, so that id always finds a line saying what failed:
/// <list type="bullet">
/// <item>A DSM envelope without <c>apiTraceId</c> (the <c>DSMEnvelopeDto.Error</c>/<c>ValidationError</c>
/// helpers do not know the request) gets it.</item>
/// <item>A <see cref="ProblemDetails"/> body gets an <c>apiTraceId</c> extension.</item>
/// <item>Any status of 400 or more is logged (warning for 4xx, error for 5xx) with the status, DSM code,
/// <c>errorIEID</c>, message and field errors; the log line itself has <c>trace=</c> the id.</item>
/// </list>
/// Registered globally; it always runs, also when another filter short-circuits the action.
/// </summary>
public sealed class ErrorResponseFilter(ILogger<ErrorResponseFilter> logger) : IAlwaysRunResultFilter
{
    /// <inheritdoc />
    public void OnResultExecuting(ResultExecutingContext context)
    {
        var traceId = context.HttpContext.GetApiTraceId();
        var result = context.Result;
        var objectValue = (result as ObjectResult)?.Value;

        switch (objectValue)
        {
            case IDsmEnvelopeDto envelope when string.IsNullOrEmpty(envelope.ApiTraceId):
                envelope.ApiTraceId = traceId;
                break;
            case ProblemDetails problem when traceId is not null:
                problem.Extensions["apiTraceId"] = traceId;
                break;
        }

        var status = (result as IStatusCodeActionResult)?.StatusCode
            ?? (result is ObjectResult ? StatusCodes.Status200OK : (int?)null);
        if (status is null || status < 400) return;

        var level = status >= 500 ? LogLevel.Error : LogLevel.Warning;
        var request = context.HttpContext.Request;
        switch (objectValue)
        {
            case IDsmEnvelopeDto envelope:
                logger.Log(level,
                    "API answered {StatusCode} for {Method} {Path}: code {Code}, errorIEID {ErrorIEID}, {Message}{Fields}",
                    status, request.Method, request.Path, envelope.Code, envelope.ErrorIEID, envelope.Message,
                    envelope.ValidationErrors is { } errors ? Describe(errors) : string.Empty);
                break;
            case ValidationProblemDetails problem:
                logger.Log(level, "API answered {StatusCode} for {Method} {Path}: {Message}{Fields}",
                    status, request.Method, request.Path, problem.Title,
                    Describe(problem.Errors.ToDictionary(e => e.Key, e => e.Value.ToList())));
                break;
            case ProblemDetails problem:
                logger.Log(level, "API answered {StatusCode} for {Method} {Path}: {Message}",
                    status, request.Method, request.Path, problem.Detail ?? problem.Title);
                break;
            default:
                logger.Log(level, "API answered {StatusCode} for {Method} {Path}: {Message}",
                    status, request.Method, request.Path, objectValue as string ?? "(no envelope)");
                break;
        }
    }

    /// <inheritdoc />
    public void OnResultExecuted(ResultExecutedContext context)
    {
    }

    private static string Describe(Dictionary<string, List<string>> errors) =>
        errors.Count == 0
            ? string.Empty
            : " (" + string.Join("; ", errors.SelectMany(e => e.Value.Select(m => $"{e.Key}: {m}"))) + ")";
}
