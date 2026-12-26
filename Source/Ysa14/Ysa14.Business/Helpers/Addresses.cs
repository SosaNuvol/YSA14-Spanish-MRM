using System.Globalization;
using System.Text;
using Ysa14.Business.Models;

namespace Ysa14.Business.Helpers;

/// <summary>
/// Compares two addresses the way a person would: case, accents, punctuation and spacing do not count, and the usual
/// abbreviations are the same word ("123 North Main Street, Apt 4" is "123 N Main St #4"). The ZIP code counts only
/// by its first five digits, and the country only when both have one.
/// </summary>
public static class Addresses
{
    private static readonly Dictionary<string, string> Words = new(StringComparer.Ordinal)
    {
        ["north"] = "n", ["south"] = "s", ["east"] = "e", ["west"] = "w",
        ["northeast"] = "ne", ["northwest"] = "nw", ["southeast"] = "se", ["southwest"] = "sw",
        ["street"] = "st", ["avenue"] = "ave", ["av"] = "ave", ["drive"] = "dr", ["road"] = "rd", ["lane"] = "ln",
        ["boulevard"] = "blvd", ["court"] = "ct", ["circle"] = "cir", ["place"] = "pl", ["parkway"] = "pkwy",
        ["highway"] = "hwy", ["terrace"] = "ter", ["trail"] = "trl", ["way"] = "wy",
        ["apartment"] = "apt", ["unit"] = "apt", ["suite"] = "apt", ["ste"] = "apt",
        ["utah"] = "ut", ["usa"] = "us", ["united states"] = "us", ["united states of america"] = "us",
    };

    /// <summary>True when the address has nothing in it.</summary>
    public static bool IsEmpty(AddressDoc? a) =>
        a is null || (Blank(a.Street1) && Blank(a.Street2) && Blank(a.City) && Blank(a.State) && Blank(a.PostalCode) && Blank(a.Country));

    /// <summary>True when the two are the same address (two empty addresses are the same).</summary>
    public static bool Same(AddressDoc? a, AddressDoc? b)
    {
        if (IsEmpty(a) || IsEmpty(b)) return IsEmpty(a) && IsEmpty(b);
        if (Key($"{a!.Street1} {a.Street2}") != Key($"{b!.Street1} {b.Street2}")) return false;
        if (Key(a.City) != Key(b.City)) return false;
        if (Key(a.State) != Key(b.State)) return false;
        if (Zip(a.PostalCode) != Zip(b.PostalCode)) return false;
        var ca = Key(a.Country);
        var cb = Key(b.Country);
        return ca.Length == 0 || cb.Length == 0 || ca == cb;
    }

    /// <summary>The address as one line: "123 Main St, Apt 4, Provo, UT 84604".</summary>
    public static string Line(AddressDoc? a)
    {
        if (IsEmpty(a)) return "";
        var cityLine = string.Join(" ", new[] { a!.State, a.PostalCode }.Where(s => !Blank(s)).Select(s => s!.Trim()));
        return string.Join(", ", new[] { a.Street1, a.Street2, a.City, cityLine }.Where(s => !Blank(s)).Select(s => s!.Trim()));
    }

    private static bool Blank(string? s) => string.IsNullOrWhiteSpace(s);

    private static string Zip(string? s)
    {
        var digits = new string((s ?? "").Where(char.IsDigit).ToArray());
        return digits.Length > 5 ? digits[..5] : digits;
    }

    /// <summary>Lower case, no accents, "#" as "apt", only letters and digits, the usual abbreviations.</summary>
    private static string Key(string? s)
    {
        if (Blank(s)) return "";
        var text = s!.Trim().ToLowerInvariant().Replace("#", " apt ");
        var plain = new StringBuilder(text.Length);
        foreach (var ch in text.Normalize(NormalizationForm.FormD))
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark) continue;
            plain.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
        }
        var whole = string.Join(" ", plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (Words.TryGetValue(whole, out var w)) return w;
        var words = whole.Split(' ').Select(x => Words.TryGetValue(x, out var y) ? y : x).ToList();
        // "apt apt 4" (from "Apt #4") is "apt 4".
        for (var i = words.Count - 1; i > 0; i--)
            if (words[i] == "apt" && words[i - 1] == "apt") words.RemoveAt(i);
        return string.Join(" ", words);
    }
}
