namespace Ysa14.Business.Helpers;

/// <summary>
/// Phones are stored as typed (Members.Phone) and, when the number can be understood, also in E.164
/// (Members.PhoneE164) for tel: links. Ward members type numbers in many formats, so anything unclear is kept as
/// typed and simply gets no E.164 form.
/// </summary>
public static class Phones
{
    /// <summary>
    /// E.164 for <paramref name="typed"/>, or null. A number with a leading + keeps its country code; a 10-digit
    /// number (or 11 digits starting with 1) is taken as US/Canada (+1).
    /// </summary>
    public static string? ToE164(string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed)) return null;
        var trimmed = typed.Trim();

        // An extension or note after the number ("x12", "ext 4", "(cell)") is not part of the dialable number.
        var cut = trimmed.IndexOfAny(['x', 'X', 'e', 'E', ',', ';']);
        if (cut > 0) trimmed = trimmed[..cut];

        var digits = new string(trimmed.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 0) return null;

        if (trimmed.StartsWith('+') || trimmed.StartsWith("00"))
        {
            if (trimmed.StartsWith("00")) digits = digits[2..];
            return digits.Length is >= 8 and <= 15 && digits[0] != '0' ? "+" + digits : null;
        }

        if (digits.Length == 10 && digits[0] is >= '2' and <= '9') return "+1" + digits;
        if (digits.Length == 11 && digits[0] == '1' && digits[1] is >= '2' and <= '9') return "+" + digits;
        return null;
    }
}
