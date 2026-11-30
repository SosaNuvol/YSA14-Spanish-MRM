using System.Text;
using NLog;

namespace Ysa14.WebApi.Host.Logging;

/// <summary>
/// Sits in front of <see cref="Console.Out"/> and sends every formatted DSM envelope to NLog, on the
/// <see cref="LoggerName"/> logger, while still passing all console output through unchanged.
/// </summary>
/// <remarks>
/// NVL9.DSM.Core prints each envelope with a single <c>Console.WriteLine(string)</c>. Under IIS that console
/// output is discarded, so this is what gets DSM output into the log files. Only text that is a whole
/// envelope is captured; anything else written to the console (including NLog's own console target) is
/// ignored. The capture runs on the request's thread, so request details (trace id, path) are available
/// to the NLog layouts.
/// </remarks>
public sealed class DsmConsoleCapture : TextWriter
{
    /// <summary>The NLog logger name that carries DSM envelopes. nlog.config routes it to the DSM files.</summary>
    public const string LoggerName = "DSM.Envelope";

    private static readonly Logger DsmLogger = LogManager.GetLogger(LoggerName);
    private static int _installed;

    private readonly TextWriter _inner;
    private readonly Action<string> _onEnvelope;

    /// <summary>Wraps <paramref name="inner"/>; <paramref name="onEnvelope"/> receives each captured envelope.</summary>
    public DsmConsoleCapture(TextWriter inner, Action<string> onEnvelope)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _onEnvelope = onEnvelope ?? throw new ArgumentNullException(nameof(onEnvelope));
    }

    /// <summary>Replaces <see cref="Console.Out"/> with a capturing writer. Safe to call more than once.</summary>
    public static void Install()
    {
        if (Interlocked.Exchange(ref _installed, 1) == 1) return;
        Console.SetOut(new DsmConsoleCapture(Console.Out, LogEnvelope));
    }

    /// <summary>Writes one formatted envelope to the <see cref="LoggerName"/> logger with its fields as properties.</summary>
    public static void LogEnvelope(string text)
    {
        var record = DsmEnvelopeText.Parse(text);
        DsmEnvelopeAudit.Record(record);

        // No message parameters, so NLog writes the text as is (braces in it are not treated as a template).
        var logEvent = new LogEventInfo(DsmEnvelopeText.LevelFor(record.Code), LoggerName, text.TrimEnd());
        foreach (var (name, value) in record.Fields)
        {
            logEvent.Properties[name] = name switch
            {
                "ExecutionTimeMs" or "LineNumber" when long.TryParse(value, out var number) => number,
                _ => value,
            };
        }
        if (record.ValidationErrors.Count > 0)
            logEvent.Properties["ValidationErrors"] = record.ValidationErrors;

        DsmLogger.Log(logEvent);
    }

    /// <inheritdoc />
    public override Encoding Encoding => _inner.Encoding;

    /// <inheritdoc />
    public override IFormatProvider FormatProvider => _inner.FormatProvider;

    /// <inheritdoc />
    public override void Write(char value) => _inner.Write(value);

    /// <inheritdoc />
    public override void Write(char[] buffer, int index, int count) => _inner.Write(buffer, index, count);

    /// <inheritdoc />
    public override void Write(string? value)
    {
        Capture(value);
        _inner.Write(value);
    }

    /// <inheritdoc />
    public override void WriteLine() => _inner.WriteLine();

    /// <inheritdoc />
    public override void WriteLine(string? value)
    {
        Capture(value);
        _inner.WriteLine(value);
    }

    /// <inheritdoc />
    public override void Flush() => _inner.Flush();

    /// <inheritdoc />
    public override Task FlushAsync() => _inner.FlushAsync();

    private void Capture(string? value)
    {
        if (!DsmEnvelopeText.IsEnvelope(value)) return;

        try
        {
            _onEnvelope(value!);
        }
        catch (Exception ex)
        {
            // Logging must never break the request that printed the envelope.
            NLog.Common.InternalLogger.Error(ex, "Could not log a DSM envelope.");
        }
    }
}
