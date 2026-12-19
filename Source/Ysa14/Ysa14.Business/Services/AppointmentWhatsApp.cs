using System.Globalization;
using System.Text.RegularExpressions;
using Ysa14.Business.Helpers;
using Ysa14.Data.Models.YSA;

namespace Ysa14.Business.Services;

/// <summary>What the page asks when it sends an appointment's WhatsApp reminder (POST /api/appointments/{id}/whatsapp).</summary>
public sealed class AppointmentWhatsAppDoc
{
    /// <summary>
    /// Add the member's goals (YSA.MemberNotes, Kind goals) to the message. Only the bishop (CanReadNotes) may; for
    /// anyone else it is ignored and the message has the day and time only.
    /// </summary>
    public bool Goals { get; set; }
}

/// <summary>What happened: sent, no-phone, off (WhatsApp is not set up) or "failed: ...", and whether the goals went in.</summary>
public sealed record AppointmentWhatsAppResult(string Result, bool Goals, string? To);

/// <summary>
/// The appointment reminder sent straight from the ward's WhatsApp number (Meta's WhatsApp Cloud API), without
/// opening WhatsApp on the phone. A message the ward starts needs an approved template: <see
/// cref="WhatsAppOptions.AppointmentTemplate"/> (name, with whom, day and time) or, with the member's goals, <see
/// cref="WhatsAppOptions.AppointmentGoalsTemplate"/> (the same and the goals). Never the reason: it is private.
/// </summary>
public static partial class AppointmentWhatsApp
{
    public const int GoalsMax = 600;

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es");

    /// <summary>"lunes 15 de diciembre a las 7:45 p. m." (as the page wrote it in the wa.me message).</summary>
    public static string When(DateTime date, TimeSpan start)
    {
        var day = date.ToString("dddd d 'de' MMMM", Es);
        var h = start.Hours % 12 == 0 ? 12 : start.Hours % 12;
        var ampm = start.Hours < 12 ? "a. m." : "p. m.";
        return $"{day} a las {h}:{start.Minutes:00} {ampm}";
    }

    /// <summary>"con el obispo", or "con el hermano ..." for a counselor.</summary>
    public static string WithWhom(string? counselorName) =>
        string.IsNullOrWhiteSpace(counselorName) ? "con el obispo" : "con el hermano " + MentorshipReminders.Clean(counselorName, 80);

    /// <summary>The first name to greet: the member's preferred name or first given name, else the typed name's first word.</summary>
    public static string FirstName(Member? member, string? personName)
    {
        var name = member is null ? personName
            : string.IsNullOrWhiteSpace(member.PreferredName) ? member.GivenNames : member.PreferredName;
        var first = MentorshipReminders.Clean(name, 60).Split(' ')[0];
        return first.Length == 0 ? "hola" : first;
    }

    /// <summary>The number to send to: the one typed on the appointment, else the member's from Miembros.</summary>
    public static string? PhoneOf(Appointment appointment, Member? member) =>
        Phones.ToE164(appointment.ContactPhone)
        ?? (string.IsNullOrWhiteSpace(appointment.ContactPhone) ? member?.PhoneE164 ?? Phones.ToE164(member?.Phone) : null);

    [GeneratedRegex(@"^\s*(?:(?:[-*+•]|\d+[.)]|#+|>|\[[ xX]\])\s*)+")]
    private static partial Regex LineMark();

    /// <summary>
    /// The goals (Markdown, one or more lines) as one template variable: one goal a line, list marks and ** taken off,
    /// joined with "; ", at most <see cref="GoalsMax"/> characters. Empty when there are none.
    /// </summary>
    public static string Goals(string? markdown) => MentorshipReminders.Clean(string.Join("; ", GoalLines(markdown)), GoalsMax);

    /// <summary>The goals (Markdown) one goal a line, with list marks and ** taken off and empty lines left out.</summary>
    public static IReadOnlyList<string> GoalLines(string? markdown) =>
        (markdown ?? "").Split('\n')
            .Select(l => LineMark().Replace(l, "").Replace("**", "").Replace("__", "").Trim().TrimEnd(';').Trim())
            .Where(l => l.Length > 0)
            .ToList();

    /// <summary>The template and its body variables, in order.</summary>
    public static (string Template, IReadOnlyList<string> Parameters) Message(WhatsAppOptions options, string firstName,
        string withWhom, string when, string? goals) =>
        string.IsNullOrWhiteSpace(goals)
            ? (options.AppointmentTemplate, [firstName, withWhom, when])
            : (options.AppointmentGoalsTemplate, [firstName, withWhom, when, goals]);

    /// <summary>"•••• 0101": enough for the page to say where it went.</summary>
    public static string Masked(string e164) => "•••• " + (e164.Length > 4 ? e164[^4..] : e164);
}
