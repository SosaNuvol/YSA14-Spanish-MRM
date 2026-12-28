using System.Text.RegularExpressions;

namespace Ysa14.Business.Helpers;

/// <summary>
/// Proxy ids (<c>{Prefix}:{PartKey}:{GUID}</c>) for the rows the page sees. Prefixes are registered in
/// Database/ProxyID-PrefixRegistry.md and never change once deployed.
/// </summary>
public static partial class ProxyIds
{
    public const string Photo = "YSPH";
    public const string Member = "YSME";
    public const string Calling = "YSCA";
    public const string MissionaryCandidate = "YSMC";
    public const string NewConvert = "YSNC";
    public const string Agenda = "YSAG";
    public const string Talk = "YSTK";
    public const string SacramentProgram = "YSSP";
    public const string TalkTopic = "YSTT";
    public const string Appointment = "YSAP";
    public const string MemberNote = "YSMN";
    public const string CalendarEvent = "YSCE";
    public const string MentorshipPerson = "YSMP";
    public const string MentorshipGoal = "YSMG";
    public const string MentorshipCheckIn = "YSMK";
    public const string MentorshipPost = "YSMS";
    public const string MentorshipPlan = "YSMI";
    public const string MedicalProvider = "YSMD";
    public const string MedicalPractice = "YSMO";
    public const string MissionPaper = "YSMR";
    public const string MedicalForm = "YSMF";
    public const string MedicalProviderReview = "YSMV";
    public const string BishopricMessage = "YSBM";
    public const string SyncRun = "YSSR";

    [GeneratedRegex(@"^(?<prefix>YS[A-Z]{2}):(?<part>P\d{3}):(?<guid>[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})$")]
    private static partial Regex ProxyPattern();

    /// <summary>A new proxy with the given prefix, in the same PartKey format Solasta uses (P000-P999).</summary>
    public static string New(string prefix)
    {
        var guid = Guid.NewGuid();
        return $"{prefix}:{PartKeyFor(guid)}:{guid}";
    }

    /// <summary>PartKey from a GUID: P + (|first four bytes as Int32| mod 1000), as Solasta's PartKeys.FromGuid.</summary>
    public static string PartKeyFor(Guid guid)
    {
        var value = BitConverter.ToInt32(guid.ToByteArray(), 0);
        var partition = Math.Abs((long)value) % 1000;
        return $"P{partition:D3}";
    }

    /// <summary>
    /// True when <paramref name="proxy"/> is a well-formed proxy with <paramref name="prefix"/>. The page creates ids
    /// for new rows itself, so the API accepts any well-formed proxy of the right kind for a new row.
    /// </summary>
    public static bool IsValid(string? proxy, string prefix)
    {
        if (string.IsNullOrEmpty(proxy) || proxy.Length > 100) return false;
        var m = ProxyPattern().Match(proxy);
        return m.Success && m.Groups["prefix"].Value == prefix;
    }

    /// <summary>The PartKey part of a valid proxy.</summary>
    public static string PartKeyOf(string proxy) => proxy.Split(':')[1];
}
