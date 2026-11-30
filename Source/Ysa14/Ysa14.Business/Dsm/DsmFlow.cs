using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Codes;
using NVL9.DSM.Core.Models;

namespace Ysa14.Business.Dsm;

/// <summary>
/// Starts and finishes DSM envelopes so that every method that owns an envelope (a DSM pure function)
/// follows the same rules:
/// <list type="number">
/// <item>The envelope starts with <see cref="Begin{T}"/> and prints once at <c>GEN-COMMON-00001</c>.</item>
/// <item>Before the method exits, on every path, it ends with exactly one printed outcome:
/// <see cref="Succeed{T}(DSMEnvelope{T}, T)"/>, <see cref="Fail{T}"/>, <see cref="Invalid{T}"/>,
/// <see cref="Error{T}"/> or <see cref="FailWith{T, TChild}"/>.</item>
/// <item>An envelope belongs to the method that started it. A caller reads the envelope its callee returns;
/// when the callee did not succeed, the caller ends its own envelope with <see cref="FailWith{T, TChild}"/>
/// (or throws <see cref="DsmChildFailedException"/> via <see cref="ValueOrThrow{T}"/> from inside a
/// lambda) instead of continuing.</item>
/// </list>
/// <see cref="Begin{T}"/> also records which envelope is running, so a callee's envelope prints with
/// <c>ParentEnvelopID</c> set to its caller's <c>RootEnvelopID</c> and inherits the caller's Api-Trace-Id.
/// That is what lets the DSM analytics rebuild the call graph from the logs.
/// </summary>
public static class DsmFlow
{
    // The envelope of the pure function that is running. AsyncLocal flows into awaited callees, and a
    // value set inside an async method is dropped when it returns, so each async method sees its caller.
    private static readonly AsyncLocal<IDSMEnvelope?> CurrentEnvelope = new();

    // Each envelope's caller, so finishing an envelope in a synchronous method hands "current" back.
    private static readonly ConditionalWeakTable<IDSMEnvelope, IDSMEnvelope> Parents = new();

    /// <summary>The envelope of the DSM pure function that is running on this call path, if any.</summary>
    public static IDSMEnvelope? Current => CurrentEnvelope.Value;

    /// <summary>
    /// Starts the envelope of the calling method, links it to the running caller's envelope, sets the
    /// trace headers (given ones win, otherwise the caller's), and prints it once.
    /// </summary>
    public static DSMEnvelope<T> Begin<T>(
        string className,
        string? apiTraceId = null,
        string? idempotencyKeyId = null,
        [CallerMemberName] string callerMemberName = "",
        [CallerFilePath] string callerFilePath = "",
        [CallerLineNumber] int callerLineNumber = 0)
    {
        var envelope = DSMEnvelope<T>.InitWithCaller(className, null, callerMemberName, callerFilePath,
            callerLineNumber, printEnvelop: false);

        var parent = CurrentEnvelope.Value;
        if (parent is not null)
        {
            envelope.SetParentID(parent.RootEnvelopID);
            Parents.AddOrUpdate(envelope, parent);
        }
        envelope.SetApiTraceId(apiTraceId ?? parent?.ApiTraceId);
        envelope.SetIdempotencyKeyId(idempotencyKeyId ?? parent?.IdempotencyKeyId);

        CurrentEnvelope.Value = envelope;
        envelope.PrintEnvelop();
        return envelope;
    }

    /// <summary>Ends the envelope as successful with <paramref name="value"/> and prints it.</summary>
    public static DSMEnvelope<T> Succeed<T>(this DSMEnvelope<T> envelope, T value)
    {
        envelope.Success(value);
        return envelope.Finished();
    }

    /// <summary>Ends the envelope as successful (no value) and prints it.</summary>
    public static DSMEnvelope<T> Succeed<T>(this DSMEnvelope<T> envelope)
    {
        envelope.Success();
        return envelope.Finished();
    }

    /// <summary>Ends the envelope with the failure <paramref name="code"/> and <paramref name="message"/> and prints it.</summary>
    public static DSMEnvelope<T> Fail<T>(this DSMEnvelope<T> envelope, DSMEnvelopeCodeEnum code, string message)
    {
        // SetState does not stop the clock, so ExecutionTime would read 0ms. Success() stops it without
        // printing; SetState then records the real outcome and prints the envelope once.
        envelope.Success(outputEnvelop: false);
        envelope.SetState(DSMEnvelopeCodeManager.Manager.Find(code), message);
        return envelope.Finished();
    }

    /// <summary>Ends the envelope as a validation failure (API-APPVLD-02020) for <paramref name="field"/> and prints it.</summary>
    public static DSMEnvelope<T> Invalid<T>(this DSMEnvelope<T> envelope, string field, string message)
    {
        envelope.AddValidationError(field, message, outputEnvelop: true);
        return envelope.Finished();
    }

    /// <summary>Ends the envelope as a validation failure (API-APPVLD-02020) with the collected errors and prints it.</summary>
    public static DSMEnvelope<T> Invalid<T>(this DSMEnvelope<T> envelope, ValidationErrorCollector collector)
    {
        envelope.SetValidationErrors(collector.GetErrors(), outputEnvelop: true);
        return envelope.Finished();
    }

    /// <summary>
    /// Ends the envelope with an unexpected exception and prints it: API-DATABASE-03020 for SQL errors,
    /// API-APPVLD-02000 for anything else.
    /// </summary>
    public static DSMEnvelope<T> Error<T>(this DSMEnvelope<T> envelope, Exception exception)
    {
        if (exception is SqlException sqlException) envelope.CaptureException(sqlException);
        else envelope.CaptureException(exception);
        envelope.PrintEnvelop();
        return envelope.Finished();
    }

    /// <summary>
    /// Ends the envelope with the outcome of a callee that did not succeed: its code, message, error id and
    /// validation errors. The callee's <c>ParentEnvelopID</c> is set to this envelope. Prints once.
    /// </summary>
    public static DSMEnvelope<T> FailWith<T, TChild>(this DSMEnvelope<T> envelope, DSMEnvelope<TChild> child)
    {
        CopyValidationErrors(envelope, child.ValidationErrors);
        envelope.ReBase(child);
        return envelope.Finished();
    }

    /// <summary>Ends the envelope with the outcome carried by a <see cref="DsmChildFailedException"/>.</summary>
    public static DSMEnvelope<T> FailWith<T>(this DSMEnvelope<T> envelope, DsmChildFailedException failure)
    {
        CopyValidationErrors(envelope, failure.ValidationErrors);
        envelope.ReBase(failure.Child);
        return envelope.Finished();
    }

    /// <summary>
    /// For a callee envelope used inside a lambda that returns a plain value: returns the callee's value
    /// when it succeeded, otherwise throws <see cref="DsmChildFailedException"/> so the method that owns the
    /// envelope can end it with <see cref="FailWith{T}(DSMEnvelope{T}, DsmChildFailedException)"/>.
    /// </summary>
    public static T ValueOrThrow<T>(this DSMEnvelope<T> child) =>
        child.IsSuccessful() ? child.Value! : throw new DsmChildFailedException(child, child.ValidationErrors);

    /// <summary>Like <see cref="ValueOrThrow{T}"/> for a callee whose value is not needed.</summary>
    public static void EnsureSucceeded<T>(this DSMEnvelope<T> child) => child.ValueOrThrow();

    private static void CopyValidationErrors<T>(DSMEnvelope<T> envelope, Dictionary<string, List<string>>? errors)
    {
        if (errors is null) return;
        foreach (var (field, messages) in errors)
            envelope.AddValidationErrors(field, messages, outputEnvelop: false);
    }

    // Hands "current" back to the caller once this envelope has its outcome (matters in sync methods).
    private static DSMEnvelope<T> Finished<T>(this DSMEnvelope<T> envelope)
    {
        if (ReferenceEquals(CurrentEnvelope.Value, envelope))
            CurrentEnvelope.Value = Parents.TryGetValue(envelope, out var parent) ? parent : null;
        return envelope;
    }
}

/// <summary>
/// Thrown by <see cref="DsmFlow.ValueOrThrow{T}"/> when a callee's envelope did not succeed. The method
/// that owns the running envelope catches it and ends its envelope with <c>FailWith</c>.
/// </summary>
public sealed class DsmChildFailedException(IDSMEnvelope child, Dictionary<string, List<string>>? validationErrors)
    : Exception(child.DTOMessage)
{
    /// <summary>The callee's envelope.</summary>
    public IDSMEnvelope Child { get; } = child;

    /// <summary>The callee's field-level validation errors, if any.</summary>
    public Dictionary<string, List<string>>? ValidationErrors { get; } = validationErrors;
}
