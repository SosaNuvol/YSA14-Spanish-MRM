namespace Ysa14.WebApi.Host.Extensions;

/// <summary>
/// The request's Api-Trace-Id. It is the error id the API returns on every response (the <c>Api-Trace-Id</c>
/// header and, in a DSM envelope, <c>apiTraceId</c>); the admin app shows it as "Error ID". The same id is
/// on every application log line of the request (<c>trace=...</c>) and in every DSM envelope it printed
/// (<c>API-Trace-Id</c>, and <c>requestTraceId</c> in the jsonl file), so one search finds the whole request.
/// </summary>
public static class ApiTraceIdExtensions
{
    /// <summary>The header and <see cref="HttpContext.Items"/> key.</summary>
    public const string HeaderName = "Api-Trace-Id";

    private const int MaxLength = 64;

    /// <summary>The request's trace id, set by <c>DSMTraceHeaderMiddleware</c>; null outside a request it handled.</summary>
    public static string? GetApiTraceId(this HttpContext context) =>
        context.Items[HeaderName] as string;

    /// <summary>
    /// True when a client-supplied trace id is safe to reuse: up to 64 letters, digits and <c>-_.:</c>.
    /// Anything else (empty, too long, spaces, line breaks) is replaced, so it cannot forge log lines or headers.
    /// </summary>
    public static bool IsValidTraceId(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > MaxLength) return false;
        foreach (var c in value)
        {
            if (!(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':')) return false;
        }
        return true;
    }
}
