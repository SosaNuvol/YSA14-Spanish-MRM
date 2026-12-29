using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;
using Ysa14.Business.Helpers;
using Ysa14.Business.Models;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>Settings for the public request page (section "Booking").</summary>
public sealed class BookingOptions
{
    public const string Section = "Booking";

    /// <summary>
    /// The key the Worker sends in X-Ysa14-Public-Key. Empty: the public endpoints answer 404 (the feature is off).
    /// Set as an IIS app pool variable (Booking__PublicKey) and as the Worker secret PUBLIC_KEY.
    /// </summary>
    public string PublicKey { get; set; } = "";

    /// <summary>How many weeks of free times the page shows.</summary>
    public int Weeks { get; set; } = 4;

    /// <summary>The first day a person can ask for: today + this (1 = from tomorrow, so the secretaries have time).</summary>
    public int MinDaysAhead { get; set; } = 1;

    /// <summary>The last day a person can ask for: today + this.</summary>
    public int MaxDaysAhead { get; set; } = 35;

    /// <summary>Requests still waiting (requested or proposed) one phone or email may have.</summary>
    public int MaxOpenPerContact { get; set; } = 2;

    /// <summary>Requests still waiting for the secretaries, in all; more are refused until they catch up.</summary>
    public int MaxPending { get; set; } = 40;
}

/// <summary>A free stretch of the bishop's time on one date ("HH:mm").</summary>
public sealed record PublicGapDto(string From, string To);

/// <summary>One appointment day: its hours and the free stretches. Never says who comes or why.</summary>
public sealed record PublicDayDto(string Date, string Start, string End, List<PublicGapDto> Free);

/// <summary>A reason members may pick.</summary>
public sealed record PublicReasonDto(string Code, string NameEs, string NameEn, int Minutes);

/// <param name="Closed">Dates in the same weeks that the bishopric blocked ("yyyy-MM-dd"), so the page
/// can say there are no appointments then. Never the day's note.</param>
public sealed record PublicSlotsDto(List<PublicReasonDto> Reasons, List<PublicDayDto> Days, List<string>? Closed = null);

/// <summary>What a person sends from the public page.</summary>
public sealed class PublicRequestDoc
{
    public string? Name { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    /// <summary>whatsapp, sms or email.</summary>
    public string? Channel { get; set; }
    public string? Reason { get; set; }
    /// <summary>"yyyy-MM-dd".</summary>
    public string? Date { get; set; }
    /// <summary>"HH:mm".</summary>
    public string? Time { get; set; }
    public string? Message { get; set; }
    /// <summary>
    /// Does the ward have the person's current address? true: it has not changed; false: <see cref="Address"/> is the new
    /// one. The page never shows the address on file (it is public), and the request never changes YSA.Members.
    /// </summary>
    public bool? AddressCurrent { get; set; }
    /// <summary>The new address, when <see cref="AddressCurrent"/> is false: street and city at least.</summary>
    public AddressDoc? Address { get; set; }
    /// <summary>Hidden field a person never fills in; a bot does.</summary>
    public string? Website { get; set; }
}

public sealed record PublicCreatedDto(string Token);

/// <summary>What the person says the appointment is for, on their private link.</summary>
public sealed class PublicReasonAnswerDoc
{
    /// <summary>A reason members may pick (<see cref="PublicReasonDto.Code"/>).</summary>
    public string? Reason { get; set; }
    /// <summary>In their own words; required with <see cref="PublicBookingFacade.OtherReason"/>, optional otherwise.</summary>
    public string? Detail { get; set; }
}

/// <summary>What the private status link shows: only this person's own appointment.</summary>
/// <param name="Reason">The reason's code, only when it is one members may pick.</param>
/// <param name="ReasonDetail">What the person wrote about the reason on this link.</param>
/// <param name="ReasonAnswered">The person already said what it is for: on this link, or when asking on the public page.</param>
/// <param name="CanSetReason">The person may say (or change) what it is for: a coming appointment whose reason is
/// empty or one members may pick (a reason only the bishopric gives, like a calling interview, stays theirs).</param>
/// <param name="Reasons">The reasons to pick from, when <paramref name="CanSetReason"/>.</param>
/// <param name="DayClosed">The bishopric blocked the appointment's date (no appointments that day).</param>
public sealed record PublicStatusDto(
    string Name, string Date, string Time, int Minutes, string? ReasonEs, string? ReasonEn, string Status,
    bool CanAccept, bool CanCancel,
    string? Reason = null, string? ReasonDetail = null, bool ReasonAnswered = false, bool CanSetReason = false,
    List<PublicReasonDto>? Reasons = null, bool DayClosed = false);

/// <summary>
/// The public request page (/cita), for anyone with the link or the QR code, without signing in. It shows only the
/// bishop's free times (never who comes or why), takes a request (status requested) that the secretaries approve,
/// decline or move in the Citas tab, and shows each person their own appointment through a private link.
/// </summary>
public interface IPublicBookingFacade
{
    Task<DSMEnvelope<PublicSlotsDto>> SlotsAsync(string? from, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<PublicCreatedDto>> RequestAsync(PublicRequestDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<PublicStatusDto>> StatusAsync(string token, CancellationToken cancellationToken = default);
    /// <summary>The person takes the other time the secretaries proposed.</summary>
    Task<DSMEnvelope<PublicStatusDto>> AcceptAsync(string token, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<PublicStatusDto>> CancelAsync(string token, CancellationToken cancellationToken = default);
    /// <summary>The person says what the appointment is for (the link the secretaries send after booking it).</summary>
    Task<DSMEnvelope<PublicStatusDto>> SetReasonAsync(string token, PublicReasonAnswerDoc doc, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed partial class PublicBookingFacade(IUnitOfWork uow, BookingOptions options) : IPublicBookingFacade
{
    private static readonly string[] Waiting = ["requested", "proposed"];
    private static readonly string[] Cancellable = ["requested", "proposed", "scheduled"];

    /// <summary>The reason whose detail the person must write ("Otro").</summary>
    public const string OtherReason = "other";

    /// <summary>The longest detail the person may write about the reason (YSA.Appointments.ReasonDetail).</summary>
    public const int MaxReasonDetail = 500;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^([01]\d|2[0-3]):[0-5]\d$")]
    private static partial Regex TimePattern();

    public static bool LooksLikeEmail(string value) => EmailPattern().IsMatch(value);

    /// <summary>The last 10 digits of a phone number (US numbers with or without +1), or null when too short.</summary>
    public static string? PhoneKey(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        return digits.Length < 7 ? null : digits.Length > 10 ? digits[^10..] : digits;
    }

    private static string Hm(TimeSpan t) => t.ToString(@"hh\:mm", CultureInfo.InvariantCulture);

    private static DSMEnvelope<T> Off<T>(DSMEnvelope<T> envelope) => envelope.NotFound("Page");

    /// <summary>What the API answers (field date) for a day the bishopric blocked.</summary>
    public const string ClosedDayError = "The bishop has no appointments that day.";

    /// <summary>The bishopric blocked this date (YSA.AppointmentDays.IsClosed).</summary>
    private Task<bool> IsClosedAsync(DateTime date, CancellationToken ct) =>
        uow.AppointmentDays.Query().AnyAsync(d => d.IsActive && d.IsClosed && d.DayDate == date, ct);

    // ---------------------------------------------------------------------------------------------- free times

    /// <summary>The hours on each date from <paramref name="first"/> to <paramref name="last"/>, and what is taken.</summary>
    private async Task<Dictionary<DateTime, (TimeSpan Start, TimeSpan End, List<(TimeSpan From, TimeSpan To)> Free)>> FreeAsync(
        DateTime first, DateTime last, CancellationToken ct)
    {
        var weekly = await uow.AppointmentHours.Query().Where(h => h.IsActive).ToListAsync(ct);
        var changes = await uow.AppointmentDays.Query().Where(d => d.IsActive && d.DayDate >= first && d.DayDate <= last).ToListAsync(ct);
        var taken = await uow.Appointments.Query()
            .Where(a => a.IsActive && a.AppointmentDate >= first && a.AppointmentDate <= last && !AppointmentsFacade.FreeStatuses.Contains(a.Status)
                // The bishop's time: a counselor's appointments do not take it.
                && a.HostUserId == null)
            .Select(a => new { a.AppointmentDate, a.StartTime, a.Minutes })
            .ToListAsync(ct);

        var result = new Dictionary<DateTime, (TimeSpan Start, TimeSpan End, List<(TimeSpan From, TimeSpan To)> Free)>();
        for (var d = first; d <= last; d = d.AddDays(1))
        {
            TimeSpan start, end;
            var change = changes.FirstOrDefault(c => c.DayDate == d);
            if (change is not null)
            {
                if (change.IsClosed || change.StartTime is null || change.EndTime is null) continue;
                (start, end) = (change.StartTime.Value, change.EndTime.Value);
            }
            else
            {
                var w = weekly.FirstOrDefault(h => h.Weekday == (int)d.DayOfWeek);
                if (w is null) continue;
                (start, end) = (w.StartTime, w.EndTime);
            }

            var free = new List<(TimeSpan From, TimeSpan To)> { (start, end) };
            foreach (var a in taken.Where(a => a.AppointmentDate == d))
            {
                var (b, e) = (a.StartTime, a.StartTime + TimeSpan.FromMinutes(a.Minutes));
                var next = new List<(TimeSpan From, TimeSpan To)>();
                foreach (var g in free)
                {
                    if (e <= g.From || b >= g.To) { next.Add(g); continue; }
                    if (b - g.From >= TimeSpan.FromMinutes(5)) next.Add((g.From, b));
                    if (g.To - e >= TimeSpan.FromMinutes(5)) next.Add((e, g.To));
                }
                free = next;
            }
            result[d] = (start, end, free);
        }
        return result;
    }

    public Task<DSMEnvelope<PublicSlotsDto>> SlotsAsync(string? from, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PublicSlotsDto>(nameof(PublicBookingFacade), async envelope =>
        {
            if (string.IsNullOrWhiteSpace(options.PublicKey)) return Off(envelope);
            var errors = new ValidationErrorCollector();
            var asked = errors.Date(from, "from");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var first = DateTime.Today.AddDays(options.MinDaysAhead);
            var lastAllowed = DateTime.Today.AddDays(options.MaxDaysAhead);
            if (asked is { } a && a > first) first = a;
            var last = first.AddDays(Math.Max(1, options.Weeks) * 7 - 1);
            if (last > lastAllowed) last = lastAllowed;

            var reasons = await PublicReasonsAsync(cancellationToken);
            // Blocked dates, so the page can say there are no appointments then instead of just leaving them out.
            List<string> closed = first > last ? [] : (await uow.AppointmentDays.Query()
                    .Where(d => d.IsActive && d.IsClosed && d.DayDate >= first && d.DayDate <= last)
                    .Select(d => d.DayDate).OrderBy(d => d).ToListAsync(cancellationToken))
                .Select(d => FacadeKit.Day(d)!).ToList();
            List<PublicDayDto> days = first > last ? [] : (await FreeAsync(first, last, cancellationToken))
                .OrderBy(kv => kv.Key)
                .Select(kv => new PublicDayDto(FacadeKit.Day(kv.Key)!, Hm(kv.Value.Start), Hm(kv.Value.End),
                    kv.Value.Free.Select(g => new PublicGapDto(Hm(g.From), Hm(g.To))).ToList()))
                .ToList();
            return envelope.Succeed(new PublicSlotsDto(reasons, days, closed));
        });

    // ---------------------------------------------------------------------------------------------- a request

    public Task<DSMEnvelope<PublicCreatedDto>> RequestAsync(PublicRequestDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PublicCreatedDto>(nameof(PublicBookingFacade), async envelope =>
        {
            if (string.IsNullOrWhiteSpace(options.PublicKey)) return Off(envelope);

            var errors = new ValidationErrorCollector();
            if (!string.IsNullOrEmpty(doc.Website)) return envelope.Invalid("name", "The request could not be sent.");
            var name = errors.Text(doc.Name, "name", 120, required: true);
            var phone = errors.Text(doc.Phone, "phone", 40);
            var email = errors.Text(doc.Email, "email", 200);
            var message = errors.Text(doc.Message, "message", 1000);
            if (email is not null && !LooksLikeEmail(email)) errors.AddError("email", "email is not an email address.");
            if (phone is not null && PhoneKey(phone) is null) errors.AddError("phone", "phone must have at least 7 digits.");
            var channel = errors.OneOf(doc.Channel, "channel", "", AppointmentsFacade.Channels);
            if (channel == "") errors.AddError("channel", "channel is required (whatsapp, sms or email).");
            // Both are required, whichever way the person wants to be told: the secretaries call to confirm and may write.
            if (phone is null) errors.AddError("phone", "phone is required.");
            if (email is null) errors.AddError("email", "email is required.");

            // The address: only when the person says it changed (or the ward may not have it), street and city at least.
            string? street1 = null, street2 = null, city = null, state = null, postal = null;
            if (doc.AddressCurrent == false)
            {
                street1 = errors.Text(doc.Address?.Street1, "address.street1", 150, required: true);
                street2 = errors.Text(doc.Address?.Street2, "address.street2", 150);
                city = errors.Text(doc.Address?.City, "address.city", 100, required: true);
                state = errors.Text(doc.Address?.State, "address.state", 100);
                postal = errors.Text(doc.Address?.PostalCode, "address.postalCode", 20);
            }

            var date = errors.Date(doc.Date, "date");
            if (date is null && !errors.GetErrors().ContainsKey("date")) errors.AddError("date", "date is required.");
            TimeSpan? time = null;
            var t = (doc.Time ?? "").Trim();
            if (t.Length == 8 && t[5] == ':') t = t[..5];
            if (TimePattern().IsMatch(t)) time = TimeSpan.ParseExact(t, @"hh\:mm", CultureInfo.InvariantCulture);
            else errors.AddError("time", "time must be a time (HH:mm).");

            var reason = string.IsNullOrWhiteSpace(doc.Reason) ? null : await uow.AppointmentReasons.Query()
                .Where(r => r.Code == doc.Reason && r.IsActive && r.IsPublic)
                .Select(r => new { r.AppointmentReasonID, r.Minutes }).FirstOrDefaultAsync(cancellationToken);
            if (reason is null) errors.AddError("reason", "Pick a reason.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var first = DateTime.Today.AddDays(options.MinDaysAhead);
            var last = DateTime.Today.AddDays(options.MaxDaysAhead);
            if (date < first || date > last) return envelope.Invalid("date", "That day can not be asked for here.");
            if (await IsClosedAsync(date!.Value, cancellationToken)) return envelope.Invalid("date", ClosedDayError);

            // The time must still be free for the reason's length.
            var minutes = reason!.Minutes;
            var free = await FreeAsync(date!.Value, date.Value, cancellationToken);
            var end = time!.Value + TimeSpan.FromMinutes(minutes);
            if (!free.TryGetValue(date.Value, out var day) || !day.Free.Any(g => g.From <= time && end <= g.To))
                return envelope.Invalid("time", "That time is no longer free. Pick another one.");

            // Limits: a person may have a couple of requests waiting, and the secretaries a manageable pile.
            var today = DateTime.Today;
            var open = await uow.Appointments.Query()
                .Where(a => a.IsActive && a.AppointmentDate >= today && Waiting.Contains(a.Status) && a.RequestedAt != null)
                .Select(a => new { a.ContactPhone, a.ContactEmail })
                .ToListAsync(cancellationToken);
            if (open.Count >= options.MaxPending)
                return envelope.Invalid("date", "There are many requests waiting right now. Please try again in a few days.");
            var key = PhoneKey(phone);
            var mine = open.Count(o => (key is not null && PhoneKey(o.ContactPhone) == key)
                || (email is not null && string.Equals(o.ContactEmail, email, StringComparison.OrdinalIgnoreCase)));
            if (mine >= options.MaxOpenPerContact)
                return envelope.Invalid("phone", "You already have requests waiting. The secretaries will contact you.");

            // A member whose phone or email matches (exactly one) is linked; anyone else stays a name.
            var members = await uow.Members.Query().Where(m => m.IsActive && (m.Phone != null || m.PhoneE164 != null || m.Email != null))
                .Select(m => new { m.MemberID, m.Phone, m.PhoneE164, m.Email })
                .ToListAsync(cancellationToken);
            var matches = members.Where(m =>
                    (key is not null && (PhoneKey(m.Phone) == key || PhoneKey(m.PhoneE164) == key))
                    || (email is not null && string.Equals(m.Email, email, StringComparison.OrdinalIgnoreCase)))
                .Select(m => m.MemberID).Distinct().ToList();
            int? memberId = matches.Count == 1 ? matches[0] : null;

            var proxy = ProxyIds.New(ProxyIds.Appointment);
            var row = new Appointment
            {
                Proxy = proxy,
                PartKey = ProxyIds.PartKeyOf(proxy),
                MemberId = memberId,
                PersonName = memberId is null ? name : null,
                AppointmentDate = date.Value,
                StartTime = time.Value,
                Minutes = minutes,
                AppointmentReasonId = reason.AppointmentReasonID,
                Status = "requested",
                // The name the person typed stays with the request, even when it is linked to a member.
                Notes = memberId is null ? null : $"Nombre en la solicitud: {name}",
                ContactPhone = phone,
                ContactEmail = email,
                ContactChannel = channel,
                RequestToken = Guid.NewGuid(),
                RequestMessage = message,
                RequestedAt = DateTimeOffset.Now,
                AddressCurrent = doc.AddressCurrent,
                NewAddressStreet1 = street1,
                NewAddressStreet2 = street2,
                NewAddressCity = city,
                NewAddressState = state,
                NewAddressPostalCode = postal,
            };
            await uow.Appointments.AddAsync(row, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new PublicCreatedDto(row.RequestToken!.Value.ToString("N")));
        });

    // ---------------------------------------------------------------------------------------------- the private link

    private async Task<Appointment?> ByTokenAsync(string token, bool track, CancellationToken ct)
    {
        if (!Guid.TryParse(token, out var g)) return null;
        return await uow.Appointments.Query(asNoTracking: !track)
            .Include(a => a.Member).Include(a => a.AppointmentReason)
            .FirstOrDefaultAsync(a => a.RequestToken == g && a.IsActive, ct);
    }

    private static PublicStatusDto ToStatus(Appointment a)
    {
        var name = a.Member is { } m ? (m.PreferredName ?? m.GivenNames.Split(' ')[0]) : (a.PersonName ?? "").Split(' ')[0];
        var future = a.AppointmentDate >= DateTime.Today;
        // Only a reason members may pick is shown; another one stays between the person and the bishopric.
        var r = a.AppointmentReason is { IsPublic: true } reason ? reason : null;
        return new PublicStatusDto(name, FacadeKit.Day(a.AppointmentDate)!, Hm(a.StartTime), a.Minutes, r?.NameEs, r?.NameEn, a.Status,
            CanAccept: future && a.Status == "proposed",
            CanCancel: future && Cancellable.Contains(a.Status),
            Reason: r?.Code,
            ReasonDetail: a.ReasonDetail,
            // Asked for on the public page: the person picked the reason there.
            ReasonAnswered: a.ReasonAnsweredAt is not null || (a.RequestedAt is not null && r is not null),
            CanSetReason: CanSetReason(a));
    }

    /// <summary>A coming appointment, still on, whose reason is empty or one members may pick.</summary>
    private static bool CanSetReason(Appointment a) =>
        a.AppointmentDate >= DateTime.Today && Cancellable.Contains(a.Status)
        && (a.AppointmentReasonId is null || a.AppointmentReason is { IsPublic: true });

    private Task<List<PublicReasonDto>> PublicReasonsAsync(CancellationToken ct) =>
        uow.AppointmentReasons.Query().Where(r => r.IsActive && r.IsPublic)
            .OrderBy(r => r.SortOrder).ThenBy(r => r.NameEs)
            .Select(r => new PublicReasonDto(r.Code, r.NameEs, r.NameEn, r.Minutes))
            .ToListAsync(ct);

    /// <summary>The status, with the reasons to pick from when the person may say what it is for.</summary>
    private async Task<PublicStatusDto> FullStatusAsync(Appointment a, CancellationToken ct)
    {
        var dto = ToStatus(a);
        if (dto.CanSetReason) dto = dto with { Reasons = await PublicReasonsAsync(ct) };
        // A blocked day: say so, and do not offer to accept a time on it.
        if (a.AppointmentDate >= DateTime.Today && await IsClosedAsync(a.AppointmentDate, ct))
            dto = dto with { DayClosed = true, CanAccept = false };
        return dto;
    }

    public Task<DSMEnvelope<PublicStatusDto>> StatusAsync(string token, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PublicStatusDto>(nameof(PublicBookingFacade), async envelope =>
        {
            if (string.IsNullOrWhiteSpace(options.PublicKey)) return Off(envelope);
            var row = await ByTokenAsync(token, false, cancellationToken);
            return row is null ? envelope.NotFound("Appointment") : envelope.Succeed(await FullStatusAsync(row, cancellationToken));
        });

    public Task<DSMEnvelope<PublicStatusDto>> AcceptAsync(string token, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PublicStatusDto>(nameof(PublicBookingFacade), async envelope =>
        {
            if (string.IsNullOrWhiteSpace(options.PublicKey)) return Off(envelope);
            var row = await ByTokenAsync(token, true, cancellationToken);
            if (row is null) return envelope.NotFound("Appointment");
            if (!ToStatus(row).CanAccept) return envelope.Invalid("status", "There is no new time to accept.");
            if (await IsClosedAsync(row.AppointmentDate, cancellationToken)) return envelope.Invalid("date", ClosedDayError);
            row.Status = "scheduled";
            // The person already knows: nothing to tell them.
            row.NotifiedStatus = "scheduled";
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(await FullStatusAsync(row, cancellationToken));
        });

    public Task<DSMEnvelope<PublicStatusDto>> CancelAsync(string token, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PublicStatusDto>(nameof(PublicBookingFacade), async envelope =>
        {
            if (string.IsNullOrWhiteSpace(options.PublicKey)) return Off(envelope);
            var row = await ByTokenAsync(token, true, cancellationToken);
            if (row is null) return envelope.NotFound("Appointment");
            if (!ToStatus(row).CanCancel) return envelope.Invalid("status", "This appointment can not be cancelled here.");
            row.Status = "cancelled";
            row.NotifiedStatus = "cancelled";
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(await FullStatusAsync(row, cancellationToken));
        });

    public Task<DSMEnvelope<PublicStatusDto>> SetReasonAsync(string token, PublicReasonAnswerDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PublicStatusDto>(nameof(PublicBookingFacade), async envelope =>
        {
            if (string.IsNullOrWhiteSpace(options.PublicKey)) return Off(envelope);
            var row = await ByTokenAsync(token, true, cancellationToken);
            if (row is null) return envelope.NotFound("Appointment");
            if (!CanSetReason(row)) return envelope.Invalid("status", "The reason of this appointment can not be changed here.");

            var errors = new ValidationErrorCollector();
            var code = (doc.Reason ?? "").Trim();
            var reason = code.Length == 0 ? null : await uow.AppointmentReasons.Query(asNoTracking: false)
                .FirstOrDefaultAsync(r => r.Code == code && r.IsActive && r.IsPublic, cancellationToken);
            if (reason is null) errors.AddError("reason", "Pick what the appointment is for.");
            var detail = errors.Text(doc.Detail, "detail", MaxReasonDetail);
            if (reason?.Code == OtherReason && detail is null) errors.AddError("detail", "Tell us what the appointment is for.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            row.AppointmentReasonId = reason!.AppointmentReasonID;
            row.AppointmentReason = reason;
            row.ReasonDetail = detail;
            row.ReasonAnsweredAt = DateTimeOffset.Now;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(await FullStatusAsync(row, cancellationToken));
        });
}
