using System.Text;
using NVL9.DSM.Core.Codes;

namespace Ysa14.WebApi.Host.Logging;

/// <summary>
/// A DSM envelope as printed by <c>DSMEnvelope.PrintEnvelop()</c>, split into named fields.
/// </summary>
/// <param name="Fields">Field name (for example <c>Code</c>, <c>ClassName</c>, <c>ExecutionTimeMs</c>) to value.</param>
/// <param name="ValidationErrors">The <c>field: error</c> lines of a validation failure, if any.</param>
public sealed record DsmEnvelopeRecord(
    IReadOnlyDictionary<string, string> Fields,
    IReadOnlyList<string> ValidationErrors)
{
    /// <summary>The envelope's status code, such as <c>GEN-COMMON-00000</c>.</summary>
    public string? Code => Fields.GetValueOrDefault("Code");
}

/// <summary>
/// Recognises and parses the formatted text that NVL9.DSM.Core writes to the console for each envelope:
/// <code>
/// || ********** ||
/// ||                UniqueIEID: ...
/// ||                      Code: GEN-COMMON-00000
/// ...
/// || ********** ||
/// </code>
/// The DSM library only writes this text to <see cref="Console.Out"/>, so the host recognises it there
/// instead of changing the submodule.
/// </summary>
public static class DsmEnvelopeText
{
    private const string LinePrefix = "||";
    private const string Border = "|| *";
    private const string BorderEnd = "* ||";

    // Labels printed by DSMEnvelope.ToString(), mapped to property names that are easy to query.
    private static readonly Dictionary<string, string> FieldNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["UniqueIEID"] = "UniqueIEID",
        ["SourceErrorIEID"] = "SourceErrorIEID",
        ["API-Trace-Id"] = "ApiTraceId",
        ["Idempotency-Key-Id"] = "IdempotencyKeyId",
        ["(Private) RootEnvelopID"] = "RootEnvelopeId",
        ["(Private) ParentEnvelopID"] = "ParentEnvelopeId",
        ["Execution Time"] = "ExecutionTimeMs",
        ["Code"] = "Code",
        ["Code Message"] = "CodeMessage",
        ["Message"] = "Message",
        ["Validation Errors"] = "ValidationErrorSummary",
        ["Class Name"] = "ClassName",
        ["Method"] = "Method",
        ["File Path"] = "FilePath",
        ["Line Number"] = "LineNumber",
    };

    // DSM status code (e.g. "API-DATABASE-03020") to its HTTP status, used to pick a log level.
    private static readonly Lazy<Dictionary<string, (int Code, string? HttpStatus)>> KnownCodes = new(LoadKnownCodes);

    /// <summary>True when <paramref name="text"/> is one whole formatted DSM envelope.</summary>
    public static bool IsEnvelope(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        var trimmed = text.AsSpan().Trim();
        return trimmed.StartsWith(Border, StringComparison.Ordinal)
            && trimmed.EndsWith(BorderEnd, StringComparison.Ordinal)
            && trimmed.Length > Border.Length + BorderEnd.Length
            && trimmed.Contains('\n');
    }

    /// <summary>Splits a formatted envelope into its fields. Unknown labels are kept with spaces and symbols removed.</summary>
    public static DsmEnvelopeRecord Parse(string text)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        var validationErrors = new List<string>();
        string? lastField = null;

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');

            if (!line.StartsWith(LinePrefix, StringComparison.Ordinal))
            {
                // A message that itself contains line breaks continues on lines without the "||" prefix.
                if (lastField is not null) fields[lastField] += "\n" + line;
                continue;
            }

            var content = line[LinePrefix.Length..].Trim();
            if (content.Length == 0 || content.StartsWith('*')) continue;

            if (content.StartsWith("- ", StringComparison.Ordinal))
            {
                validationErrors.Add(content[2..].Trim());
                lastField = null;
                continue;
            }

            var colon = content.IndexOf(':');
            if (colon <= 0) continue;

            var label = content[..colon].Trim();
            var value = content[(colon + 1)..].Trim();
            var name = FieldNames.TryGetValue(label, out var known) ? known : ToPropertyName(label);

            if (name == "ExecutionTimeMs" && value.EndsWith("ms", StringComparison.Ordinal))
                value = value[..^2];

            fields[name] = value;
            lastField = name;
        }

        return new DsmEnvelopeRecord(fields, validationErrors);
    }

    /// <summary>
    /// Log level for an envelope: Info for initialised and successful blocks, Error for codes that map to
    /// an HTTP 5xx, Warn for every other failure.
    /// </summary>
    public static NLog.LogLevel LevelFor(string? code)
    {
        if (string.IsNullOrEmpty(code) || !KnownCodes.Value.TryGetValue(code, out var known))
            return NLog.LogLevel.Warn;

        if (known.Code is (int)DSMEnvelopeCodeEnum.GEN_COMMON_00000 or (int)DSMEnvelopeCodeEnum.GEN_COMMON_00001)
            return NLog.LogLevel.Info;

        return int.TryParse(known.HttpStatus, out var status) && status >= 500
            ? NLog.LogLevel.Error
            : NLog.LogLevel.Warn;
    }

    private static string ToPropertyName(string label)
    {
        var sb = new StringBuilder(label.Length);
        foreach (var c in label)
        {
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        }
        return sb.Length > 0 ? sb.ToString() : "Field";
    }

    private static Dictionary<string, (int Code, string? HttpStatus)> LoadKnownCodes()
    {
        var result = new Dictionary<string, (int, string?)>(StringComparer.OrdinalIgnoreCase);
        foreach (var codeEnum in Enum.GetValues<DSMEnvelopeCodeEnum>())
        {
            try
            {
                var code = DSMEnvelopeCodeManager.Manager.Find(codeEnum);
                if (!string.IsNullOrEmpty(code.StatusCode))
                    result[code.StatusCode] = (code.Code, code.HttpStatus);
            }
            catch (KeyNotFoundException)
            {
                // An enum value without a registered code; nothing to map.
            }
        }
        return result;
    }
}
