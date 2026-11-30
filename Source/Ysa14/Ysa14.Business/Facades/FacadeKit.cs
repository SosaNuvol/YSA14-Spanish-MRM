using System.Globalization;
using System.Runtime.CompilerServices;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Codes;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;

namespace Ysa14.Business.Facades;

/// <summary>Shared pieces for the facades: envelope plumbing, outcome codes and input checks.</summary>
internal static class FacadeKit
{
    /// <summary>
    /// Runs a facade method as a DSM pure function: begins its envelope, and ends it with <c>Error</c> if the body
    /// throws. The body ends the envelope itself on every other path (Succeed, Fail, Invalid or FailWith).
    /// </summary>
    public static async Task<DSMEnvelope<T>> Run<T>(string className, Func<DSMEnvelope<T>, Task<DSMEnvelope<T>>> body,
        [CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        var envelope = DsmFlow.Begin<T>(className, callerMemberName: member, callerFilePath: file, callerLineNumber: line);
        try
        {
            return await body(envelope);
        }
        catch (Exception ex)
        {
            return envelope.Error(ex);
        }
    }

    /// <summary>Ends the envelope as "not found" (the controller answers 404).</summary>
    public static DSMEnvelope<T> NotFound<T>(this DSMEnvelope<T> envelope, string what) =>
        envelope.Fail(DSMEnvelopeCodeEnum.API_APPVLD_02010, what + " not found.");

    /// <summary>Ends the envelope as "forbidden" (the controller answers 403).</summary>
    public static DSMEnvelope<T> Forbidden<T>(this DSMEnvelope<T> envelope) =>
        envelope.Fail(DSMEnvelopeCodeEnum.API_DATABASE_03022, "Only the bishopric and clerks can see or change this.");

    /// <summary>Trimmed text, or null when empty; adds an error when longer than <paramref name="max"/>.</summary>
    public static string? Text(this ValidationErrorCollector errors, string? value, string field, int max, bool required = false)
    {
        var v = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (required && v is null) errors.AddError(field, $"{field} is required.");
        if (v is not null && v.Length > max) errors.AddError(field, $"{field} can be at most {max} characters.");
        return v;
    }

    /// <summary>A "yyyy-MM-dd" date, or null when empty; adds an error when it is not a date.</summary>
    public static DateTime? Date(this ValidationErrorCollector errors, string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (DateTime.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d;
        errors.AddError(field, $"{field} must be a date (yyyy-MM-dd).");
        return null;
    }

    /// <summary>The value when it is one of <paramref name="allowed"/>; otherwise an error and the fallback.</summary>
    public static string OneOf(this ValidationErrorCollector errors, string? value, string field, string fallback, params string[] allowed)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        if (allowed.Contains(value)) return value;
        errors.AddError(field, $"{field} must be one of: {string.Join(", ", allowed)}.");
        return fallback;
    }

    public static string? Day(DateTime? d) => d?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static long Ms(DateTimeOffset d) => d.ToUnixTimeMilliseconds();
}
