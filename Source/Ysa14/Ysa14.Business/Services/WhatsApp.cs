using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Ysa14.Business.Facades;
using Ysa14.Business.Helpers;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Services;

/// <summary>
/// Settings for sending WhatsApp messages with Meta's WhatsApp Cloud API (section "WhatsApp"). Empty AccessToken or
/// PhoneNumberId: WhatsApp is off and nothing is ever sent.
/// </summary>
public sealed class WhatsAppOptions
{
    public const string Section = "WhatsApp";

    /// <summary>
    /// A permanent token of a Meta system user with whatsapp_business_messaging. Secret: IIS app pool variable
    /// WhatsApp__AccessToken or user-secrets; never in appsettings.
    /// </summary>
    public string AccessToken { get; set; } = "";

    /// <summary>The ward's WhatsApp business number's id (WhatsApp Manager, API setup). Not secret.</summary>
    public string PhoneNumberId { get; set; } = "";

    /// <summary>The Graph API version in the address (https://graph.facebook.com/{version}/...).</summary>
    public string ApiVersion { get; set; } = "v23.0";

    /// <summary>
    /// The approved utility template for the weekly goal reminder. Its body has three variables: {{1}} the person's
    /// first name, {{2}} how many goals they have, {{3}} the goals: the ones the bishop keeps for them in Citas
    /// (YSA.MemberNotes, Kind goals) and their active goals in the program (README, "WhatsApp reminders").
    /// </summary>
    public string ReminderTemplate { get; set; } = "pmm_recordatorio_semanal";

    /// <summary>
    /// The approved utility template for an appointment reminder sent from Citas. Body variables: {{1}} first name,
    /// {{2}} with whom ("con el obispo"), {{3}} day and time (README, "WhatsApp reminders").
    /// </summary>
    public string AppointmentTemplate { get; set; } = "cita_recordatorio";

    /// <summary>The same reminder with the member's goals, sent by the bishop: {{4}} the goals, separated by "; ".</summary>
    public string AppointmentGoalsTemplate { get; set; } = "cita_recordatorio_metas";

    /// <summary>The templates' language code, as approved in WhatsApp Manager.</summary>
    public string TemplateLanguage { get; set; } = "es";

    public bool Enabled => !string.IsNullOrWhiteSpace(AccessToken) && !string.IsNullOrWhiteSpace(PhoneNumberId);
}

/// <summary>What WhatsApp answered: sent (with its message id), or why not.</summary>
public sealed record WhatsAppResult(bool Sent, string? MessageId, string? Error);

/// <summary>Sends WhatsApp template messages.</summary>
public interface IWhatsAppSender
{
    bool Enabled { get; }

    /// <summary>Send an approved template to <paramref name="toE164"/> with its body variables, in order.</summary>
    Task<WhatsAppResult> SendTemplateAsync(string toE164, string template, string language, IReadOnlyList<string> bodyParameters,
        CancellationToken cancellationToken = default);
}

/// <summary>What one weekly run did (POST /api/jobs/mentorship-reminders).</summary>
public sealed class ReminderRunDoc
{
    /// <summary>False: WhatsApp is not set up on this server, so nothing was tried.</summary>
    public bool Enabled { get; set; }
    public int Sent { get; set; }
    public int Failed { get; set; }
    /// <summary>Agreed to reminders but got none this time: no phone, no active goals, or already reminded this week.</summary>
    public int Skipped { get; set; }
}

/// <summary>
/// The weekly WhatsApp reminder of a person's goals: the goals the bishop keeps for them in Citas (the Goals box,
/// YSA.MemberNotes Kind goals, when the person is a ward member) and their active goals in the mentorship program.
/// Only people who agreed
/// (YSA.MentorshipPeople.WhatsAppReminders) get it, and at most one a week. Each attempt is recorded on the person
/// (LastReminderAt, LastReminderResult) so the bishopric sees whether it reached them.
/// </summary>
public sealed class MentorshipReminders(IUnitOfWork uow, IWhatsAppSender sender, WhatsAppOptions options)
{
    /// <summary>A person reminded less than this long ago is not reminded again by the weekly run.</summary>
    public static readonly TimeSpan MinGap = TimeSpan.FromDays(6);

    /// <summary>At most this many goals go in the message; the rest are counted ("y 2 más").</summary>
    public const int MaxTitles = 6;

    /// <summary>The goals variable is cut to this many characters (WhatsApp allows 1024 in the whole message).</summary>
    public const int GoalsMax = 600;

    public const string Sent = "sent", NoPhone = "no-phone", NoGoals = "no-goals", Off = "off", FailedPrefix = "failed: ";

    public bool Enabled => sender.Enabled;

    /// <summary>
    /// A template variable: WhatsApp refuses new lines, tabs and more than four spaces in a row in one, so they become
    /// single spaces; and it is cut to <paramref name="max"/> characters.
    /// </summary>
    public static string Clean(string? text, int max)
    {
        var s = Regex.Replace(text ?? "", @"\s+", " ").Trim();
        return s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";
    }

    /// <summary>
    /// The template's three body variables: first name, how many goals, and the goals ("Leer el Libro de Mormón; Ir al
    /// templo; y 2 más").
    /// </summary>
    public static IReadOnlyList<string> Parameters(string name, IReadOnlyList<string> goalTitles)
    {
        var first = Clean(name, 60).Split(' ')[0];
        if (first.Length == 0) first = "hola";
        // A goal's own final period would double the template's (". ."), so it is dropped.
        var shown = goalTitles.Take(MaxTitles).Select(t => Clean(t, 80).TrimEnd('.', ';', ' ')).Where(t => t.Length > 0).ToList();
        var titles = string.Join("; ", shown);
        if (goalTitles.Count > shown.Count) titles += $"; y {goalTitles.Count - shown.Count} más";
        return [first, goalTitles.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), Clean(titles, GoalsMax)];
    }

    /// <summary>
    /// The goals for the message: first the ones in the member's Citas Goals box (Markdown, one goal a line), then the
    /// program goals' titles, without repeating one that is in both.
    /// </summary>
    public static IReadOnlyList<string> Goals(string? citasGoals, IEnumerable<string> programGoals)
    {
        var all = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in AppointmentWhatsApp.GoalLines(citasGoals).Concat(programGoals.Select(t => Clean(t, 200))))
            if (g.Length > 0 && seen.Add(Clean(g, 200))) all.Add(g);
        return all;
    }

    /// <summary>The number to send to: the program's phone, else the member's.</summary>
    public static string? PhoneOf(MentorshipPerson person, Member? member) =>
        Phones.ToE164(person.Phone) ?? (string.IsNullOrWhiteSpace(person.Phone) ? member?.PhoneE164 ?? Phones.ToE164(member?.Phone) : null);

    /// <summary>
    /// Send the reminder to one person now (a tracked row) and record the result on it. The caller saves. Answers
    /// <see cref="Sent"/>, <see cref="NoPhone"/>, <see cref="NoGoals"/>, <see cref="Off"/> or "failed: ...".
    /// </summary>
    public async Task<string> SendAsync(MentorshipPerson person, CancellationToken cancellationToken = default)
    {
        if (!sender.Enabled) return Off;
        var member = person.MemberId is null ? null
            : await uow.Members.Query().FirstOrDefaultAsync(m => m.MemberID == person.MemberId, cancellationToken);
        var result = await TrySendAsync(person, member, cancellationToken);
        person.LastReminderAt = DateTimeOffset.UtcNow;
        person.LastReminderResult = result.Length > 300 ? result[..300] : result;
        return result;
    }

    private async Task<string> TrySendAsync(MentorshipPerson person, Member? member, CancellationToken ct)
    {
        var phone = PhoneOf(person, member);
        if (phone is null) return NoPhone;
        var program = await uow.MentorshipGoals.Query()
            .Where(g => g.IsActive && g.PersonId == person.MentorshipPersonID && g.Status == "active")
            .OrderBy(g => g.TargetDate == null).ThenBy(g => g.TargetDate).ThenBy(g => g.Title)
            .Select(g => g.Title).ToListAsync(ct);
        // The member's own goals from Citas (the bishop's Goals box), sent only to the member's own phone.
        var citas = person.MemberId is not { } memberId ? null
            : await uow.MemberNotes.Query().Where(n => n.IsActive && n.Kind == "goals" && n.MemberId == memberId)
                .Select(n => n.Body).FirstOrDefaultAsync(ct);
        var titles = Goals(citas, program);
        if (titles.Count == 0) return NoGoals;

        var name = !string.IsNullOrWhiteSpace(person.PersonName) ? person.PersonName!
            : member is null ? ""
            : string.IsNullOrWhiteSpace(member.PreferredName) ? member.GivenNames ?? "" : member.PreferredName!;
        var sent = await sender.SendTemplateAsync(phone, options.ReminderTemplate, options.TemplateLanguage, Parameters(name, titles), ct);
        return sent.Sent ? Sent : FailedPrefix + (sent.Error ?? "unknown");
    }

    /// <summary>
    /// The weekly run: everyone active who agreed (PMs and mentors), not reminded in the last <see cref="MinGap"/>.
    /// Saves after each person, so a run that stops half way does not send twice.
    /// </summary>
    public async Task<ReminderRunDoc> RunWeeklyAsync(CancellationToken cancellationToken = default)
    {
        var run = new ReminderRunDoc { Enabled = sender.Enabled };
        if (!sender.Enabled) return run;
        var since = DateTimeOffset.UtcNow - MinGap;
        var people = await uow.MentorshipPeople.Query(asNoTracking: false)
            .Where(p => p.IsActive && p.WhatsAppReminders && (p.Kind == MentorshipFacade.Pm || p.Kind == MentorshipFacade.Mentor))
            .ToListAsync(cancellationToken);
        foreach (var person in people)
        {
            if (person.LastReminderAt is { } last && last > since) { run.Skipped++; continue; }
            var result = await SendAsync(person, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
            if (result == Sent) run.Sent++;
            else if (result.StartsWith(FailedPrefix, StringComparison.Ordinal)) run.Failed++;
            else run.Skipped++;
        }
        return run;
    }
}
