using Microsoft.AspNetCore.Mvc;
using Ysa14.Business.Models;
using Ysa14.WebApi.Host.Extensions;

namespace Ysa14.WebApi.Host.Filters;

/// <summary>
/// The 400 that <c>[ApiController]</c> returns when a request body or parameter cannot be read (bad JSON, a
/// missing required field, a wrong type). It is a DSM envelope like every other error, with the field errors
/// in <c>validationErrors</c> and the request's Api-Trace-Id, instead of ASP.NET's ProblemDetails.
/// </summary>
public static class ModelValidationResponse
{
    /// <summary>Used as <c>ApiBehaviorOptions.InvalidModelStateResponseFactory</c>.</summary>
    public static IActionResult Create(ActionContext context)
    {
        var errors = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .ToDictionary(
                entry => FieldName(entry.Key),
                entry => entry.Value!.Errors
                    .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "The value is not valid." : e.ErrorMessage)
                    .ToList());

        var envelope = DSMEnvelopeDto<object>.ValidationError(errors);
        envelope.ApiTraceId = context.HttpContext.GetApiTraceId();
        return new BadRequestObjectResult(envelope);
    }

    // "$.amount" (System.Text.Json path) reads as "amount"; an empty key is the whole body.
    private static string FieldName(string key)
    {
        var name = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        return string.IsNullOrEmpty(name) || name == "$" ? "body" : name;
    }
}
