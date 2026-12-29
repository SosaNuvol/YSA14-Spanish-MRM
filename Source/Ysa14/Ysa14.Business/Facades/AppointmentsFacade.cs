using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;
using Ysa14.Business.Helpers;
using Ysa14.Business.Models;
using Ysa14.Business.Security;
using Ysa14.Business.Services;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>An appointment with the bishop (YSA.Appointments).</summary>
public sealed class AppointmentDoc
{
    public string Id { get; set; } = "";
    /// <summary>Member proxy, or empty for someone not on the roster (then <see cref="Name"/>).</summary>
    public string? MemberId { get; set; }
    public string? Name { get; set; }
    /// <summary>"yyyy-MM-dd".</summary>
    public string? Date { get; set; }
    /// <summary>Start, "HH:mm" (24 hours).</summary>
    public string? Time { get; set; }
    /// <summary>Length in minutes (5-240). Empty: the reason's usual length, or 15.</summary>
    public int? Minutes { get; set; }
    /// <summary>The reason's code (YSA.AppointmentReasons), or empty.</summary>
    public string? Reason { get; set; }
    /// <summary>requested (asked on the public page), proposed (another time offered, waiting for the person),
    /// scheduled, done, noshow, cancelled or declined.</summary>
    public string? Status { get; set; }
    public string? Notes { get; set; }
    /// <summary>How to reach the person.</summary>
    public string? Phone { get; set; }
    public string? Email { get; set; }
    /// <summary>How the person prefers to be told: whatsapp, sms or email.</summary>
    public string? Channel { get; set; }
    /// <summary>What the person wrote on the public page. Read only.</summary>
    public string? Message { get; set; }
    /// <summary>When it came from the public page (ms), or empty when the secretaries booked it. Read only.</summary>
    public long? Requested { get; set; }
    /// <summary>The person's private status link token (/cita?t=...), where they also say what the appointment is for.
    /// Every appointment gets one when saved: the page may send a new random one (32 hex digits) so it can open the
    /// message with the link right away; after that it never changes.</summary>
    public string? Token { get; set; }
    /// <summary>What the person wrote about the reason on their link (required when they pick "other"). Read only.</summary>
    public string? ReasonDetail { get; set; }
    /// <summary>When the person said what the appointment is for on their link (ms), or empty. Read only.</summary>
    public long? ReasonAnswered { get; set; }
    /// <summary>From the public page: true the person said the ward has their current address, false they wrote a new
    /// one (<see cref="NewAddress"/>), empty not asked. Read only.</summary>
    public bool? AddressCurrent { get; set; }
    /// <summary>The new address the person wrote on the public page, for the secretaries to put in Miembros. Read only.</summary>
    public AddressDoc? NewAddress { get; set; }
    /// <summary>The status the person was last told about (set by the page's "Avisar" button).</summary>
    public string? Notified { get; set; }
    /// <summary>Who receives the person: a counselor's key (<see cref="AppointmentHostDto.Key"/>), or empty for the bishop.</summary>
    public string? Host { get; set; }
    /// <summary>The person confirmed they are coming (the secretaries called them). True marks it (keeping the first
    /// mark), false takes it off, empty leaves it as it is. Changing the date or time takes it off.</summary>
    public bool? Confirmed { get; set; }
    /// <summary>When it was marked as confirmed (ms), or empty. Read only.</summary>
    public long? ConfirmedAt { get; set; }
    /// <summary>Who marked it as confirmed (a name), or empty. Read only.</summary>
    public string? ConfirmedBy { get; set; }
    public long? Updated { get; set; }
}

/// <summary>A counselor who receives appointments (YSA.AppUsers.AppointmentHost). No email: only a name and a key.</summary>
/// <param name="Key">YSA.AppUsers.UserKey.</param>
/// <param name="Host">counselor1 or counselor2.</param>
public sealed record AppointmentHostDto(string Key, string Name, string Host);

/// <summary>A reason for an appointment as the page sends it. The whole reason is sent each time.</summary>
public sealed class AppointmentReasonDoc
{
    public string? NameEs { get; set; }
    public string? NameEn { get; set; }
    /// <summary>Order in the list. Empty puts a new reason last.</summary>
    public int? Sort { get; set; }
    /// <summary>Usual length in minutes (5-240, default 15).</summary>
    public int? Minutes { get; set; }
    /// <summary>Default true for a new reason; unchanged when empty.</summary>
    public bool? Active { get; set; }
    /// <summary>Members may pick it on the public page. Default true for a new reason; unchanged when empty.</summary>
    public bool? Public { get; set; }
}

/// <summary>A reason for an appointment. Inactive ones are sent too, so old appointments keep their label.</summary>
public sealed record AppointmentReasonDto(string Code, string NameEs, string NameEn, int Sort, int Minutes, bool Active, bool Public);

/// <summary>The usual hours on one weekday. <see cref="Weekday"/>: 0 = Sunday ... 6 = Saturday.</summary>
public sealed class WeeklyHoursDoc
{
    public int Weekday { get; set; }
    /// <summary>"HH:mm".</summary>
    public string? Start { get; set; }
    /// <summary>"HH:mm", after <see cref="Start"/>.</summary>
    public string? End { get; set; }
    /// <summary>False: no appointments on that weekday.</summary>
    public bool Active { get; set; } = true;
}

/// <summary>A change on one date: other hours (or an extra day), or closed.</summary>
public sealed class AppointmentDayDoc
{
    /// <summary>"yyyy-MM-dd". Taken from the URL when saving.</summary>
    public string? Date { get; set; }
    /// <summary>"HH:mm"; required unless <see cref="Closed"/>.</summary>
    public string? Start { get; set; }
    public string? End { get; set; }
    /// <summary>The bishop does not see anyone that day.</summary>
    public bool Closed { get; set; }
    public string? Notes { get; set; }
    /// <summary>When <see cref="Closed"/>: the appointments on that date (ids) to cancel with it. Only the ones still on
    /// (requested, proposed or scheduled) change; each keeps the status the person was last told about, so it waits in
    /// Solicitudes › Por avisar until the secretaries send the notice. Empty: none is cancelled.</summary>
    public List<string>? Cancel { get; set; }
}

/// <summary>The bishop's hours: the weekly ones and the changes on single dates (recent and future).</summary>
public sealed record AppointmentScheduleDto(List<WeeklyHoursDoc> Weekly, List<AppointmentDayDoc> Days);

/// <summary>
/// The bishop's appointments (Citas tab), for the bishopric and the clerks and secretaries (SuperAdmin and Admin) only:
/// the list says who meets the bishop and why. The appointments, the reason catalog and the hours.
/// </summary>
public interface IAppointmentsFacade
{
    /// <summary>Active appointments from a year ago on (a counselor: only their own).</summary>
    Task<DSMEnvelope<List<AppointmentDoc>>> ListAsync(CancellationToken cancellationToken = default);
    /// <summary>The counselors who receive appointments.</summary>
    Task<DSMEnvelope<List<AppointmentHostDto>>> HostsAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, AppointmentDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>
    /// Send the appointment's reminder now from the ward's WhatsApp number, without opening WhatsApp. The bishop may
    /// add the member's goals. Whoever may change the appointment may send it.
    /// </summary>
    Task<DSMEnvelope<AppointmentWhatsAppResult>> SendWhatsAppAsync(string id, AppointmentWhatsAppDoc doc, CancellationToken cancellationToken = default);

    Task<DSMEnvelope<List<AppointmentReasonDto>>> ReasonsAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> SaveReasonAsync(string code, AppointmentReasonDoc doc, CancellationToken cancellationToken = default);

    /// <summary>The weekly hours and the day changes from 60 days ago on.</summary>
    Task<DSMEnvelope<AppointmentScheduleDto>> ScheduleAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> SaveWeeklyAsync(int weekday, WeeklyHoursDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> SaveDayAsync(string date, AppointmentDayDoc doc, CancellationToken cancellationToken = default);
    /// <summary>Takes the change off a date: it goes back to the weekly hours.</summary>
    Task<DSMEnvelope<bool>> DeleteDayAsync(string date, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed partial class AppointmentsFacade(IUnitOfWork uow, ICurrentUser user, IWhatsAppSender whatsApp, WhatsAppOptions whatsAppOptions)
    : IAppointmentsFacade
{
    public static readonly string[] Statuses = ["requested", "proposed", "scheduled", "done", "noshow", "cancelled", "declined"];
    /// <summary>Statuses of an appointment that is still on: it can be cancelled.</summary>
    public static readonly string[] OpenStatuses = ["requested", "proposed", "scheduled"];
    /// <summary>Statuses that do not take the bishop's time.</summary>
    public static readonly string[] FreeStatuses = ["cancelled", "declined"];
    public static readonly string[] Channels = ["whatsapp", "sms", "email"];
    public const int MinMinutes = 5;
    public const int MaxMinutes = 240;

    [GeneratedRegex("^[a-z0-9_]{2,40}$")]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"^([01]\d|2[0-3]):[0-5]\d$")]
    private static partial Regex TimePattern();

    /// <summary>"HH:mm" as a time of day, or null when empty; adds an error when it is not one.</summary>
    private static TimeSpan? Time(ValidationErrorCollector errors, string? value, string field, bool required = false)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required) errors.AddError(field, $"{field} is required.");
            return null;
        }
        var v = value.Trim();
        // Accept "HH:mm:ss" from browsers that send seconds; keep only hours and minutes.
        if (v.Length == 8 && v[5] == ':') v = v[..5];
        if (TimePattern().IsMatch(v)) return TimeSpan.ParseExact(v, @"hh\:mm", CultureInfo.InvariantCulture);
        errors.AddError(field, $"{field} must be a time (HH:mm).");
        return null;
    }

    private static string Hm(TimeSpan t) => t.ToString(@"hh\:mm", CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------------------------------------- appointments

    public Task<DSMEnvelope<List<AppointmentDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<AppointmentDoc>>(nameof(AppointmentsFacade), async envelope =>
        {
            if (!user.CanSeeAppointments) return envelope.Forbidden();
            var from = DateTime.Today.AddYears(-1);
            var query = uow.Appointments.Query().Where(a => a.IsActive && a.AppointmentDate >= from);
            // A counselor sees only the people they receive.
            if (user.SeesOnlyOwnAppointments)
            {
                var me = user.UserKey ?? Guid.Empty;
                query = query.Where(a => a.HostUser != null && a.HostUser.UserKey == me);
            }
            var rows = await query
                .Select(a => new
                {
                    a,
                    MemberProxy = a.Member != null ? a.Member.Proxy : null,
                    ReasonCode = a.AppointmentReason != null ? a.AppointmentReason.Code : null,
                    HostKey = a.HostUser != null ? (Guid?)a.HostUser.UserKey : null,
                    ConfirmedName = a.ConfirmedByUser != null ? a.ConfirmedByUser.DisplayName : null,
                    ConfirmedEmail = a.ConfirmedByUser != null ? a.ConfirmedByUser.Email : null,
                })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows
                .OrderBy(r => r.a.AppointmentDate).ThenBy(r => r.a.StartTime)
                .Select(r => new AppointmentDoc
                {
                    Id = r.a.Proxy,
                    MemberId = r.MemberProxy,
                    Name = r.a.PersonName,
                    Date = FacadeKit.Day(r.a.AppointmentDate),
                    Time = Hm(r.a.StartTime),
                    Minutes = r.a.Minutes,
                    Reason = r.ReasonCode,
                    Status = r.a.Status,
                    Notes = r.a.Notes,
                    Phone = r.a.ContactPhone,
                    Email = r.a.ContactEmail,
                    Channel = r.a.ContactChannel,
                    Message = r.a.RequestMessage,
                    Requested = r.a.RequestedAt is { } at ? at.ToUnixTimeMilliseconds() : null,
                    Token = r.a.RequestToken?.ToString("N"),
                    ReasonDetail = r.a.ReasonDetail,
                    ReasonAnswered = r.a.ReasonAnsweredAt is { } ra ? ra.ToUnixTimeMilliseconds() : null,
                    AddressCurrent = r.a.AddressCurrent,
                    NewAddress = r.a.NewAddressStreet1 is null && r.a.NewAddressCity is null ? null : new AddressDoc
                    {
                        Street1 = r.a.NewAddressStreet1,
                        Street2 = r.a.NewAddressStreet2,
                        City = r.a.NewAddressCity,
                        State = r.a.NewAddressState,
                        PostalCode = r.a.NewAddressPostalCode,
                    },
                    Notified = r.a.NotifiedStatus,
                    Host = r.HostKey?.ToString(),
                    Confirmed = r.a.ConfirmedAt is not null,
                    ConfirmedAt = r.a.ConfirmedAt is { } ca ? ca.ToUnixTimeMilliseconds() : null,
                    ConfirmedBy = r.a.ConfirmedAt is null ? null : UserName(r.ConfirmedName, r.ConfirmedEmail),
                    Updated = FacadeKit.Ms(r.a.ModifiedDate),
                }).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, AppointmentDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(AppointmentsFacade), async envelope =>
        {
            if (!user.CanSeeAppointments) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.Appointment)) return envelope.Invalid("id", "Not an appointment id.");

            var errors = new ValidationErrorCollector();
            var name = errors.Text(doc.Name, "name", 200);
            var date = errors.Date(doc.Date, "date");
            if (date is null && !errors.GetErrors().ContainsKey("date")) errors.AddError("date", "date is required.");
            var time = Time(errors, doc.Time, "time", required: true);
            var status = errors.OneOf(doc.Status, "status", "scheduled", Statuses);
            var notes = errors.Text(doc.Notes, "notes", 2000);
            var phone = errors.Text(doc.Phone, "phone", 40);
            var email = errors.Text(doc.Email, "email", 200);
            if (email is not null && !PublicBookingFacade.LooksLikeEmail(email)) errors.AddError("email", "email is not an email address.");
            var channel = string.IsNullOrWhiteSpace(doc.Channel) ? null : errors.OneOf(doc.Channel, "channel", "whatsapp", Channels);
            var notified = string.IsNullOrWhiteSpace(doc.Notified) ? null : errors.OneOf(doc.Notified, "notified", "scheduled", Statuses);
            if (doc.Minutes is < MinMinutes or > MaxMinutes)
                errors.AddError("minutes", $"minutes must be between {MinMinutes} and {MaxMinutes}.");
            if (time is { } t && t.Add(TimeSpan.FromMinutes(doc.Minutes ?? MinMinutes)) > TimeSpan.FromHours(24))
                errors.AddError("time", "The appointment must end before midnight.");
            var memberId = await Lookups.MemberIdAsync(uow, errors, doc.MemberId, cancellationToken);
            Lookups.RequirePerson(errors, memberId, name);

            var row = await uow.Appointments.Query(asNoTracking: false).Include(a => a.HostUser).FirstOrDefaultAsync(a => a.Proxy == id, cancellationToken);
            if (row is not null && !row.IsActive) return envelope.NotFound("Appointment");

            // Who receives the person. A counselor keeps only their own appointments, and they stay theirs.
            int? hostId;
            if (user.SeesOnlyOwnAppointments)
            {
                var me = await uow.AppUsers.Query().Where(u => u.UserKey == user.UserKey && u.IsActive)
                    .Select(u => (int?)u.AppUserID).FirstOrDefaultAsync(cancellationToken);
                if (me is null || (row is not null && row.HostUserId != me)) return envelope.NotFound("Appointment");
                hostId = me;
            }
            else hostId = await HostIdAsync(errors, doc.Host, row, cancellationToken);

            // The reason must be active, unless the appointment already had it (an old appointment keeps its reason).
            int? reasonId = null;
            var reasonMinutes = 15;
            if (!string.IsNullOrWhiteSpace(doc.Reason))
            {
                var reason = await uow.AppointmentReasons.Query().Where(r => r.Code == doc.Reason)
                    .Select(r => new { r.AppointmentReasonID, r.IsActive, r.Minutes }).FirstOrDefaultAsync(cancellationToken);
                if (reason is null || (!reason.IsActive && row?.AppointmentReasonId != reason.AppointmentReasonID))
                    errors.AddError("reason", "That reason does not exist.");
                else
                {
                    reasonId = reason.AppointmentReasonID;
                    reasonMinutes = reason.Minutes;
                }
            }
            if (errors.HasErrors()) return envelope.Invalid(errors);

            if (row is null)
            {
                row = new Appointment { Proxy = id, PartKey = ProxyIds.PartKeyOf(id) };
                await uow.Appointments.AddAsync(row, cancellationToken);
            }

            // The person confirmed a date and time: another date or time needs a new call.
            if (row.ConfirmedAt is not null && (row.AppointmentDate != date!.Value || row.StartTime != time!.Value || doc.Confirmed == false))
            {
                row.ConfirmedAt = null;
                row.ConfirmedByUserId = null;
            }
            if (doc.Confirmed == true && row.ConfirmedAt is null)
            {
                row.ConfirmedAt = DateTimeOffset.Now;
                row.ConfirmedByUserId = await uow.AppUsers.Query().Where(u => u.UserKey == user.UserKey && u.IsActive)
                    .Select(u => (int?)u.AppUserID).FirstOrDefaultAsync(cancellationToken);
            }

            row.MemberId = memberId;
            row.PersonName = memberId is null ? name : null;
            row.AppointmentDate = date!.Value;
            row.StartTime = time!.Value;
            row.Minutes = doc.Minutes ?? reasonMinutes;
            row.AppointmentReasonId = reasonId;
            row.Status = status;
            row.Notes = notes;
            row.ContactPhone = phone;
            row.ContactEmail = email;
            row.ContactChannel = channel;
            row.NotifiedStatus = notified;
            row.HostUserId = hostId;
            // Every appointment gets a private status link, where the person also says what it is for. The page may
            // bring its own new random token, so the message with the link opens on the same tap; it never changes after.
            row.RequestToken ??= Guid.TryParseExact(doc.Token ?? "", "N", out var pageToken) && pageToken != Guid.Empty
                ? pageToken : Guid.NewGuid();

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(AppointmentsFacade), async envelope =>
        {
            if (!user.CanSeeAppointments) return envelope.Forbidden();
            var row = await uow.Appointments.Query(asNoTracking: false).Include(a => a.HostUser).FirstOrDefaultAsync(a => a.Proxy == id && a.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Appointment");
            if (user.SeesOnlyOwnAppointments && row.HostUser?.UserKey != user.UserKey) return envelope.NotFound("Appointment");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<AppointmentWhatsAppResult>> SendWhatsAppAsync(string id, AppointmentWhatsAppDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<AppointmentWhatsAppResult>(nameof(AppointmentsFacade), async envelope =>
        {
            if (!user.CanSeeAppointments) return envelope.Forbidden();
            var row = await uow.Appointments.Query().Include(a => a.HostUser).Include(a => a.Member)
                .FirstOrDefaultAsync(a => a.Proxy == id && a.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Appointment");
            if (user.SeesOnlyOwnAppointments && row.HostUser?.UserKey != user.UserKey) return envelope.NotFound("Appointment");
            if (!whatsApp.Enabled) return envelope.Succeed(new AppointmentWhatsAppResult(MentorshipReminders.Off, false, null));

            var phone = AppointmentWhatsApp.PhoneOf(row, row.Member);
            if (phone is null) return envelope.Succeed(new AppointmentWhatsAppResult(MentorshipReminders.NoPhone, false, null));

            // The goals are the bishop's to share: only when the bishop sends, and only the member's own.
            string? goals = null;
            if (doc.Goals && user.CanReadNotes && row.MemberId is { } memberId)
            {
                var body = await uow.MemberNotes.Query()
                    .Where(n => n.IsActive && n.Kind == "goals" && n.MemberId == memberId)
                    .Select(n => n.Body).FirstOrDefaultAsync(cancellationToken);
                goals = AppointmentWhatsApp.Goals(body);
                if (goals.Length == 0) goals = null;
            }

            var host = row.HostUser is { } h ? UserName(h.DisplayName, h.Email) : null;
            var (template, parameters) = AppointmentWhatsApp.Message(whatsAppOptions, AppointmentWhatsApp.FirstName(row.Member, row.PersonName),
                AppointmentWhatsApp.WithWhom(host), AppointmentWhatsApp.When(row.AppointmentDate, row.StartTime), goals);
            var sent = await whatsApp.SendTemplateAsync(phone, template, whatsAppOptions.TemplateLanguage, parameters, cancellationToken);
            var result = sent.Sent ? MentorshipReminders.Sent : MentorshipReminders.FailedPrefix + (sent.Error ?? "unknown");
            return envelope.Succeed(new AppointmentWhatsAppResult(result, sent.Sent && goals is not null, AppointmentWhatsApp.Masked(phone)));
        });

    /// <summary>A person's name for the page: the display name, or the start of the email.</summary>
    private static string UserName(string? displayName, string? email) =>
        !string.IsNullOrWhiteSpace(displayName) ? displayName! : (email ?? "").Split('@')[0];

    /// <summary>The AppUserID of the counselor whose key is <paramref name="key"/> (empty: the bishop, null).</summary>
    private async Task<int?> HostIdAsync(ValidationErrorCollector errors, string? key, Appointment? row, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        if (!Guid.TryParse(key, out var g))
        {
            errors.AddError("host", "host is not a counselor.");
            return null;
        }
        // An appointment keeps the counselor it had, even if that person no longer receives appointments.
        if (row?.HostUser is { } current && current.UserKey == g) return current.AppUserID;
        var id = await uow.AppUsers.Query().Where(u => u.UserKey == g && u.IsActive && u.AppointmentHost != null)
            .Select(u => (int?)u.AppUserID).FirstOrDefaultAsync(ct);
        if (id is null) errors.AddError("host", "host is not a counselor.");
        return id;
    }

    public Task<DSMEnvelope<List<AppointmentHostDto>>> HostsAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<AppointmentHostDto>>(nameof(AppointmentsFacade), async envelope =>
        {
            if (!user.CanSeeAppointments) return envelope.Forbidden();
            var rows = await uow.AppUsers.Query().Where(u => u.IsActive && u.AppointmentHost != null)
                .OrderBy(u => u.AppointmentHost)
                .Select(u => new { u.UserKey, u.DisplayName, u.Email, u.AppointmentHost })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(u => new AppointmentHostDto(u.UserKey.ToString(),
                UserName(u.DisplayName, u.Email), u.AppointmentHost!)).ToList());
        });

    // ---------------------------------------------------------------------------------------------- reasons

    public Task<DSMEnvelope<List<AppointmentReasonDto>>> ReasonsAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<AppointmentReasonDto>>(nameof(AppointmentsFacade), async envelope =>
        {
            if (!user.CanSeeAppointments) return envelope.Forbidden();
            var rows = await uow.AppointmentReasons.Query().OrderBy(r => r.SortOrder).ThenBy(r => r.NameEs).ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(r => new AppointmentReasonDto(r.Code, r.NameEs, r.NameEn, r.SortOrder, r.Minutes, r.IsActive, r.IsPublic)).ToList());
        });

    public Task<DSMEnvelope<bool>> SaveReasonAsync(string code, AppointmentReasonDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(AppointmentsFacade), async envelope =>
        {
            // A counselor who sees only their own appointments reads the reasons and hours but does not change them.
            if (!user.CanManageAppointments || user.SeesOnlyOwnAppointments) return envelope.Forbidden();

            var errors = new ValidationErrorCollector();
            if (string.IsNullOrEmpty(code) || !CodePattern().IsMatch(code))
                errors.AddError("code", "code must be 2-40 lowercase letters, digits or _.");
            var nameEs = errors.Text(doc.NameEs, "nameEs", 150, required: true);
            var nameEn = errors.Text(doc.NameEn, "nameEn", 150) ?? nameEs;
            if (doc.Sort is < 0 or > 100000) errors.AddError("sort", "sort must be between 0 and 100000.");
            if (doc.Minutes is < MinMinutes or > MaxMinutes)
                errors.AddError("minutes", $"minutes must be between {MinMinutes} and {MaxMinutes}.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.AppointmentReasons.Query(asNoTracking: false).FirstOrDefaultAsync(r => r.Code == code, cancellationToken);
            if (row is null)
            {
                var last = await uow.AppointmentReasons.Query().Select(r => (int?)r.SortOrder).MaxAsync(cancellationToken);
                row = new AppointmentReason { Code = code, SortOrder = (last ?? 0) + 10, Minutes = 15, IsPublic = true };
                await uow.AppointmentReasons.AddAsync(row, cancellationToken);
            }
            row.NameEs = nameEs!;
            row.NameEn = nameEn!;
            if (doc.Sort is { } sort) row.SortOrder = sort;
            if (doc.Minutes is { } minutes) row.Minutes = minutes;
            if (doc.Active is { } active) row.IsActive = active;
            if (doc.Public is { } isPublic) row.IsPublic = isPublic;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    // ---------------------------------------------------------------------------------------------- hours

    public Task<DSMEnvelope<AppointmentScheduleDto>> ScheduleAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<AppointmentScheduleDto>(nameof(AppointmentsFacade), async envelope =>
        {
            if (!user.CanSeeAppointments) return envelope.Forbidden();
            var weekly = await uow.AppointmentHours.Query().OrderBy(h => h.Weekday).ToListAsync(cancellationToken);
            var from = DateTime.Today.AddDays(-60);
            var days = await uow.AppointmentDays.Query().Where(d => d.IsActive && d.DayDate >= from).OrderBy(d => d.DayDate)
                .ToListAsync(cancellationToken);
            return envelope.Succeed(new AppointmentScheduleDto(
                weekly.Select(h => new WeeklyHoursDoc { Weekday = h.Weekday, Start = Hm(h.StartTime), End = Hm(h.EndTime), Active = h.IsActive }).ToList(),
                days.Select(d => new AppointmentDayDoc
                {
                    Date = FacadeKit.Day(d.DayDate),
                    Start = d.StartTime is { } s ? Hm(s) : null,
                    End = d.EndTime is { } e ? Hm(e) : null,
                    Closed = d.IsClosed,
                    Notes = d.Notes,
                }).ToList()));
        });

    public Task<DSMEnvelope<bool>> SaveWeeklyAsync(int weekday, WeeklyHoursDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(AppointmentsFacade), async envelope =>
        {
            // A counselor who sees only their own appointments reads the reasons and hours but does not change them.
            if (!user.CanManageAppointments || user.SeesOnlyOwnAppointments) return envelope.Forbidden();
            var errors = new ValidationErrorCollector();
            if (weekday is < 0 or > 6) errors.AddError("weekday", "weekday must be 0 (Sunday) to 6 (Saturday).");
            var start = Time(errors, doc.Start, "start", required: doc.Active);
            var end = Time(errors, doc.End, "end", required: doc.Active);
            if (start is { } s && end is { } e && e <= s) errors.AddError("end", "end must be after start.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.AppointmentHours.Query(asNoTracking: false).FirstOrDefaultAsync(h => h.Weekday == weekday, cancellationToken);
            if (row is null)
            {
                // Turning off a weekday that has no hours: nothing to keep.
                if (!doc.Active) return envelope.Succeed(true);
                row = new AppointmentHour { Weekday = (byte)weekday };
                await uow.AppointmentHours.AddAsync(row, cancellationToken);
            }
            // A weekday turned off keeps its last hours, so turning it on again brings them back.
            if (start is not null && end is not null)
            {
                row.StartTime = start.Value;
                row.EndTime = end.Value;
            }
            row.IsActive = doc.Active;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<bool>> SaveDayAsync(string date, AppointmentDayDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(AppointmentsFacade), async envelope =>
        {
            // A counselor who sees only their own appointments reads the reasons and hours but does not change them.
            if (!user.CanManageAppointments || user.SeesOnlyOwnAppointments) return envelope.Forbidden();
            var errors = new ValidationErrorCollector();
            var day = errors.Date(date, "date");
            if (day is null && !errors.GetErrors().ContainsKey("date")) errors.AddError("date", "date is required.");
            TimeSpan? start = null, end = null;
            if (!doc.Closed)
            {
                start = Time(errors, doc.Start, "start", required: true);
                end = Time(errors, doc.End, "end", required: true);
                if (start is { } s && end is { } e && e <= s) errors.AddError("end", "end must be after start.");
            }
            var notes = errors.Text(doc.Notes, "notes", 500);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            // One row per date (UQ_AppointmentDays_DayDate): a change taken off earlier is reused.
            var row = await uow.AppointmentDays.Query(asNoTracking: false).FirstOrDefaultAsync(d => d.DayDate == day!.Value, cancellationToken);
            if (row is null)
            {
                row = new AppointmentDay { DayDate = day!.Value };
                await uow.AppointmentDays.AddAsync(row, cancellationToken);
            }
            row.IsClosed = doc.Closed;
            row.StartTime = start;
            row.EndTime = end;
            row.Notes = notes;
            row.IsActive = true;

            // Closing a day can cancel the appointments on it, in the same save. The person is not told here: the
            // appointment waits in Por avisar (status cancelled, not yet notified) for the secretaries' one-tap notice.
            if (doc.Closed && doc.Cancel is { Count: > 0 } ids)
            {
                var proxies = ids.Where(i => !string.IsNullOrWhiteSpace(i)).Distinct().Take(500).ToList();
                var cancel = await uow.Appointments.Query(asNoTracking: false)
                    .Where(a => a.IsActive && a.AppointmentDate == day!.Value && proxies.Contains(a.Proxy) && OpenStatuses.Contains(a.Status))
                    .ToListAsync(cancellationToken);
                foreach (var a in cancel)
                {
                    a.Status = "cancelled";
                    var why = "Cancelada: día sin citas" + (notes is null ? "." : $" ({notes}).");
                    var all = string.IsNullOrWhiteSpace(a.Notes) ? why : a.Notes + "\n" + why;
                    a.Notes = all.Length > 2000 ? all[..2000] : all;
                }
            }

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<bool>> DeleteDayAsync(string date, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(AppointmentsFacade), async envelope =>
        {
            // A counselor who sees only their own appointments reads the reasons and hours but does not change them.
            if (!user.CanManageAppointments || user.SeesOnlyOwnAppointments) return envelope.Forbidden();
            var errors = new ValidationErrorCollector();
            var day = errors.Date(date, "date");
            if (day is null) return envelope.Invalid("date", "date must be a date (yyyy-MM-dd).");
            var row = await uow.AppointmentDays.Query(asNoTracking: false).FirstOrDefaultAsync(d => d.DayDate == day.Value && d.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Day change");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });
}
