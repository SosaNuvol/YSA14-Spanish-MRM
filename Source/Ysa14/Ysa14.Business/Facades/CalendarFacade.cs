using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;
using Ysa14.Business.Helpers;
using Ysa14.Business.Models;
using Ysa14.Business.Security;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>One occurrence on the ward calendar (YSA.CalendarEvents).</summary>
public sealed class CalendarEventDoc
{
    public string Id { get; set; } = "";
    public string? Title { get; set; }
    /// <summary>The activity of this occurrence: plain text with line breaks and http(s) links, never HTML.</summary>
    public string? Description { get; set; }
    /// <summary>Who organizes it (Cuórum de élderes, Sociedad de Socorro, Actividades, ...).</summary>
    public string? Organizer { get; set; }
    public string? Location { get; set; }
    /// <summary>"yyyy-MM-dd".</summary>
    public string? Date { get; set; }
    /// <summary>"HH:mm", or empty for an all-day event.</summary>
    public string? Start { get; set; }
    /// <summary>"HH:mm", at or after <see cref="Start"/>; optional.</summary>
    public string? End { get; set; }
    /// <summary>proposed (waits for the bishopric), approved or declined. Only a SuperAdmin approves or declines.</summary>
    public string? Status { get; set; }
    /// <summary>The bishopric's note (why it was declined, what to change). Only a SuperAdmin writes it.</summary>
    public string? DecisionNote { get; set; }
    /// <summary>The flyer: a photo proxy from POST /api/photos, or empty for none.</summary>
    public string? FlyerId { get; set; }
    /// <summary>Read only: the series the occurrence belongs to (a GUID), or null for a one-time event.</summary>
    public string? Series { get; set; }
    /// <summary>Read only: weekly, biweekly or monthly, for an occurrence of a series.</summary>
    public string? Recurrence { get; set; }
    /// <summary>Read only: who proposed it (email).</summary>
    public string? ProposedBy { get; set; }
    /// <summary>Read only: who approved or declined it (email).</summary>
    public string? DecidedBy { get; set; }
    /// <summary>Read only: when it was approved or declined (Unix ms).</summary>
    public long? Decided { get; set; }
    public long? Updated { get; set; }

    /// <summary>
    /// Write only, for a new event: make it a series, one occurrence per date (each with its own activity and its own
    /// approval). The first occurrence is this one.
    /// </summary>
    public CalendarRepeatDoc? Repeat { get; set; }

    /// <summary>
    /// Write only, for an occurrence of a series: also give the title, organizer, place, times and flyer to the
    /// series' later occurrences. Their activity (description) and dates stay their own.
    /// </summary>
    public bool ApplyToSeries { get; set; }
}

/// <summary>How a new event repeats.</summary>
public sealed class CalendarRepeatDoc
{
    /// <summary>weekly, biweekly (every two weeks) or monthly (the same weekday of the month).</summary>
    public string? Every { get; set; }
    /// <summary>For monthly: which weekday of the month: 1 to 4, or 5 for the last one. Default: the first date's.</summary>
    public int? Week { get; set; }
    /// <summary>"yyyy-MM-dd": the last date it may fall on. At most a year after the first date.</summary>
    public string? Until { get; set; }
}

/// <summary>The bishopric's decision on the proposed occurrences of a series.</summary>
public sealed class CalendarDecisionDoc
{
    /// <summary>approved or declined.</summary>
    public string? Status { get; set; }
    public string? Note { get; set; }
    /// <summary>"yyyy-MM-dd": only occurrences on or after it. Empty: all of them.</summary>
    public string? From { get; set; }
}

/// <summary>
/// The ward calendar. Leaders, Admins and SuperAdmins (<see cref="ICurrentUser.IsAdmin"/>) propose and edit events
/// and see every status; only a SuperAdmin (the bishopric) approves or declines them. Members see approved events
/// only, without the bishopric's notes. When a leader changes an approved or declined event, it goes back to proposed
/// for the bishopric to look at again.
/// </summary>
public interface ICalendarFacade
{
    Task<DSMEnvelope<List<CalendarEventDoc>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, CalendarEventDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Approve or decline every occurrence of a series that is still proposed. Returns how many changed.</summary>
    Task<DSMEnvelope<int>> DecideSeriesAsync(string series, CalendarDecisionDoc doc, CancellationToken cancellationToken = default);

    /// <summary>Delete the occurrences of a series on or after <paramref name="from"/> (all when empty). Returns how many.</summary>
    Task<DSMEnvelope<int>> DeleteSeriesAsync(string series, string? from, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed partial class CalendarFacade(IUnitOfWork uow, ICurrentUser user) : ICalendarFacade
{
    public const string Proposed = "proposed";
    public const string Approved = "approved";
    public const string Declined = "declined";
    public static readonly string[] Statuses = [Proposed, Approved, Declined];
    public static readonly string[] Recurrences = ["weekly", "biweekly", "monthly"];

    /// <summary>The most occurrences one series may have (a year of weekly events).</summary>
    public const int MaxOccurrences = 60;

    /// <summary>The longest a series may run, in days from its first date.</summary>
    public const int MaxSeriesDays = 366;

    public Task<DSMEnvelope<List<CalendarEventDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<CalendarEventDoc>>(nameof(CalendarFacade), async envelope =>
        {
            var from = DateTime.Today.AddYears(-1);
            var query = uow.CalendarEvents.Query().Where(e => e.IsActive && e.EventDate >= from);
            // Members see what the bishopric approved, and nothing about how it was decided.
            if (!user.IsAdmin) query = query.Where(e => e.Status == Approved);
            var rows = await query.OrderBy(e => e.EventDate).ThenBy(e => e.StartTime).ToListAsync(cancellationToken);

            var photoIds = rows.Where(r => r.FlyerPhotoId is not null).Select(r => r.FlyerPhotoId!.Value).Distinct().ToList();
            var flyers = photoIds.Count == 0
                ? new Dictionary<int, string>()
                : await uow.Photos.Query().Where(p => photoIds.Contains(p.PhotoID) && p.IsActive)
                    .ToDictionaryAsync(p => p.PhotoID, p => p.Proxy, cancellationToken);

            return envelope.Succeed(rows.Select(r =>
            {
                var d = ToDoc(r, r.FlyerPhotoId is { } f && flyers.TryGetValue(f, out var proxy) ? proxy : null);
                if (!user.IsAdmin)
                {
                    d.DecisionNote = null;
                    d.ProposedBy = null;
                    d.DecidedBy = null;
                    d.Decided = null;
                }
                return d;
            }).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, CalendarEventDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(CalendarFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.CalendarEvent)) return envelope.Invalid("id", "Not a calendar event id.");

            var errors = new ValidationErrorCollector();
            var title = errors.Text(doc.Title, "title", 200, required: true);
            var description = errors.Text(doc.Description?.Replace("\r\n", "\n"), "description", 4000);
            var organizer = errors.Text(doc.Organizer, "organizer", 150);
            var location = errors.Text(doc.Location, "location", 200);
            var date = errors.Date(doc.Date, "date");
            if (date is null && !errors.GetErrors().ContainsKey("date")) errors.AddError("date", "date is required.");
            var start = Time(errors, doc.Start, "start");
            var end = Time(errors, doc.End, "end");
            if (end is not null && start is null && !errors.GetErrors().ContainsKey("start"))
                errors.AddError("end", "end needs a start time.");
            else if (end is not null && start is not null && end < start)
                errors.AddError("end", "end must be at or after start.");
            var status = errors.OneOf(doc.Status, "status", Proposed, Statuses);
            var note = errors.Text(doc.DecisionNote?.Replace("\r\n", "\n"), "decisionNote", 1000);
            var flyerProxy = string.IsNullOrWhiteSpace(doc.FlyerId) ? null : doc.FlyerId.Trim();
            if (flyerProxy is not null && !ProxyIds.IsValid(flyerProxy, ProxyIds.Photo)) errors.AddError("flyerId", "Not a photo id.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            int? flyerId = null;
            if (flyerProxy is not null)
            {
                flyerId = await uow.Photos.Query().Where(p => p.Proxy == flyerProxy && p.IsActive)
                    .Select(p => (int?)p.PhotoID).FirstOrDefaultAsync(cancellationToken);
                if (flyerId is null) return envelope.Invalid("flyerId", "That flyer was not found.");
            }

            var row = await uow.CalendarEvents.Query(asNoTracking: false).FirstOrDefaultAsync(e => e.Proxy == id, cancellationToken);
            var isNew = row is null;
            if (row is not null && !row.IsActive) return envelope.NotFound("Calendar event");

            // Only the bishopric approves or declines. Anyone else may only leave the status as it is, or ask again.
            if (!user.IsSuperAdmin && status != Proposed && (isNew || status != row!.Status)) return envelope.Forbidden();

            List<DateTime>? dates = null;
            string? recurrence = null;
            if (isNew && doc.Repeat is not null && !string.IsNullOrWhiteSpace(doc.Repeat.Every))
            {
                recurrence = errors.OneOf(doc.Repeat.Every, "repeat.every", "weekly", Recurrences);
                var until = errors.Date(doc.Repeat.Until, "repeat.until");
                if (until is null && !errors.GetErrors().ContainsKey("repeat.until")) errors.AddError("repeat.until", "repeat.until is required.");
                if (doc.Repeat.Week is < 1 or > 5) errors.AddError("repeat.week", "repeat.week must be 1 to 5 (5 is the last).");
                if (errors.HasErrors()) return envelope.Invalid(errors);
                if (until <= date) return envelope.Invalid("repeat.until", "repeat.until must be after the first date.");
                if ((until!.Value - date!.Value).TotalDays > MaxSeriesDays)
                    return envelope.Invalid("repeat.until", "A series can run for at most a year.");
                dates = Occurrences(date.Value, recurrence, doc.Repeat.Week, until.Value);
                if (dates.Count > MaxOccurrences)
                    return envelope.Invalid("repeat.until", $"A series can have at most {MaxOccurrences} dates.");
                if (dates.Count == 0) return envelope.Invalid("repeat", "The series has no dates.");
            }

            if (row is null)
            {
                row = new CalendarEvent { Proxy = id, PartKey = ProxyIds.PartKeyOf(id), ProposedBy = user.Email, Status = Proposed };
                await uow.CalendarEvents.AddAsync(row, cancellationToken);
            }

            var changed = isNew || row.Title != title || row.Description != description || row.Organizer != organizer
                || row.Location != location || row.EventDate != date!.Value || row.StartTime != start || row.EndTime != end
                || row.FlyerPhotoId != flyerId;

            row.Title = title!;
            row.Description = description;
            row.Organizer = organizer;
            row.Location = location;
            row.StartTime = start;
            row.EndTime = end;
            row.FlyerPhotoId = flyerId;

            if (dates is not null)
            {
                // A new series: this row is its first date (the first date the pattern gives), and one row per other date.
                row.SeriesKey = Guid.NewGuid();
                row.Recurrence = recurrence;
                row.EventDate = dates[0];
            }
            else
            {
                row.EventDate = date!.Value;
            }

            Decide(row, status, note, changed);

            if (dates is not null)
            {
                foreach (var d in dates.Skip(1))
                {
                    var proxy = ProxyIds.New(ProxyIds.CalendarEvent);
                    var copy = new CalendarEvent
                    {
                        Proxy = proxy,
                        PartKey = ProxyIds.PartKeyOf(proxy),
                        SeriesKey = row.SeriesKey,
                        Recurrence = row.Recurrence,
                        Title = row.Title,
                        Description = row.Description,
                        Organizer = row.Organizer,
                        Location = row.Location,
                        EventDate = d,
                        StartTime = row.StartTime,
                        EndTime = row.EndTime,
                        FlyerPhotoId = row.FlyerPhotoId,
                        Status = row.Status,
                        DecisionNote = row.DecisionNote,
                        ProposedBy = row.ProposedBy,
                        DecidedBy = row.DecidedBy,
                        DecidedDate = row.DecidedDate,
                    };
                    await uow.CalendarEvents.AddAsync(copy, cancellationToken);
                }
            }
            else if (doc.ApplyToSeries && row.SeriesKey is { } key)
            {
                var later = await uow.CalendarEvents.Query(asNoTracking: false)
                    .Where(e => e.SeriesKey == key && e.IsActive && e.EventDate > row.EventDate && e.Proxy != row.Proxy)
                    .ToListAsync(cancellationToken);
                foreach (var e in later)
                {
                    var differs = e.Title != row.Title || e.Organizer != row.Organizer || e.Location != row.Location
                        || e.StartTime != row.StartTime || e.EndTime != row.EndTime || e.FlyerPhotoId != row.FlyerPhotoId;
                    if (!differs) continue;
                    e.Title = row.Title;
                    e.Organizer = row.Organizer;
                    e.Location = row.Location;
                    e.StartTime = row.StartTime;
                    e.EndTime = row.EndTime;
                    e.FlyerPhotoId = row.FlyerPhotoId;
                    // The bishopric's own change keeps each occurrence's decision; a leader's sends it back to them.
                    if (!user.IsSuperAdmin) Decide(e, Proposed, null, true);
                }
            }

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(CalendarFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var row = await uow.CalendarEvents.Query(asNoTracking: false).FirstOrDefaultAsync(e => e.Proxy == id && e.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Calendar event");
            // An approved event is the bishopric's to take off the calendar.
            if (row.Status == Approved && !user.IsSuperAdmin) return envelope.Forbidden();
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<int>> DecideSeriesAsync(string series, CalendarDecisionDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<int>(nameof(CalendarFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            if (!Guid.TryParse(series, out var key)) return envelope.NotFound("Series");
            var errors = new ValidationErrorCollector();
            var status = errors.OneOf(doc.Status, "status", "", Approved, Declined);
            if (status == "" && !errors.HasErrors()) errors.AddError("status", "status is required.");
            var note = errors.Text(doc.Note?.Replace("\r\n", "\n"), "note", 1000);
            var from = errors.Date(doc.From, "from");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var query = uow.CalendarEvents.Query(asNoTracking: false).Where(e => e.SeriesKey == key && e.IsActive);
            if (!await query.AnyAsync(cancellationToken)) return envelope.NotFound("Series");
            if (from is { } f) query = query.Where(e => e.EventDate >= f);
            // Occurrences the bishopric already decided one by one keep that decision.
            var rows = await query.Where(e => e.Status == Proposed).ToListAsync(cancellationToken);
            foreach (var e in rows) Decide(e, status, note, false);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(rows.Count);
        });

    public Task<DSMEnvelope<int>> DeleteSeriesAsync(string series, string? from, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<int>(nameof(CalendarFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (!Guid.TryParse(series, out var key)) return envelope.NotFound("Series");
            var errors = new ValidationErrorCollector();
            var fromDate = errors.Date(from, "from");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var query = uow.CalendarEvents.Query(asNoTracking: false).Where(e => e.SeriesKey == key && e.IsActive);
            if (fromDate is { } f) query = query.Where(e => e.EventDate >= f);
            var rows = await query.ToListAsync(cancellationToken);
            if (rows.Count == 0) return envelope.NotFound("Series");
            if (!user.IsSuperAdmin && rows.Any(e => e.Status == Approved)) return envelope.Forbidden();
            foreach (var e in rows) e.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(rows.Count);
        });

    /// <summary>
    /// Sets the status. A SuperAdmin's approve or decline records who and when (and the note). Anyone else's change to
    /// an approved or declined event sends it back to proposed; the bishopric's last note stays for them to read.
    /// </summary>
    private void Decide(CalendarEvent row, string requested, string? note, bool changed)
    {
        if (user.IsSuperAdmin)
        {
            if (requested != Proposed && (row.Status != requested || row.DecisionNote != note || row.DecidedBy is null))
            {
                row.DecidedBy = user.Email;
                row.DecidedDate = DateTimeOffset.UtcNow;
            }
            else if (requested == Proposed)
            {
                row.DecidedBy = null;
                row.DecidedDate = null;
            }
            row.DecisionNote = note;
            row.Status = requested;
            return;
        }

        if (changed && row.Status != Proposed)
        {
            row.Status = Proposed;
            row.DecidedBy = null;
            row.DecidedDate = null;
        }
    }

    /// <summary>
    /// The dates of a series from <paramref name="first"/> to <paramref name="until"/>. Monthly keeps the weekday of
    /// <paramref name="first"/> and falls on the <paramref name="week"/>th one of each month (5: the last one); a
    /// month without that weekday is skipped. When <paramref name="first"/> is not such a day, the series starts on
    /// the next one.
    /// </summary>
    public static List<DateTime> Occurrences(DateTime first, string every, int? week, DateTime until)
    {
        var dates = new List<DateTime>();
        if (every is "weekly" or "biweekly")
        {
            var step = every == "weekly" ? 7 : 14;
            for (var d = first; d <= until && dates.Count <= MaxOccurrences; d = d.AddDays(step)) dates.Add(d);
            return dates;
        }

        var n = week ?? WeekOfMonth(first);
        var month = new DateTime(first.Year, first.Month, 1);
        while (month <= until && dates.Count <= MaxOccurrences)
        {
            var d = NthWeekday(month.Year, month.Month, first.DayOfWeek, n);
            if (d is { } day && day >= first && day <= until) dates.Add(day);
            month = month.AddMonths(1);
        }
        return dates;
    }

    /// <summary>1 to 4 for the first to fourth of its weekday in the month; 5 when it is the last one.</summary>
    public static int WeekOfMonth(DateTime d)
    {
        if (d.AddDays(7).Month != d.Month) return 5;
        return (d.Day - 1) / 7 + 1;
    }

    /// <summary>The <paramref name="n"/>th <paramref name="weekday"/> of the month (5: the last), or null when there is none.</summary>
    public static DateTime? NthWeekday(int year, int month, DayOfWeek weekday, int n)
    {
        if (n >= 5)
        {
            var last = new DateTime(year, month, DateTime.DaysInMonth(year, month));
            while (last.DayOfWeek != weekday) last = last.AddDays(-1);
            return last;
        }
        var d = new DateTime(year, month, 1);
        while (d.DayOfWeek != weekday) d = d.AddDays(1);
        d = d.AddDays(7 * (n - 1));
        return d.Month == month ? d : null;
    }

    [GeneratedRegex(@"^([01]\d|2[0-3]):[0-5]\d$")]
    private static partial Regex TimePattern();

    /// <summary>"HH:mm" as a time of day, or null when empty; adds an error when it is not one.</summary>
    private static TimeSpan? Time(ValidationErrorCollector errors, string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim();
        if (v.Length == 8 && v[5] == ':') v = v[..5];
        if (TimePattern().IsMatch(v)) return TimeSpan.ParseExact(v, @"hh\:mm", CultureInfo.InvariantCulture);
        errors.AddError(field, $"{field} must be a time (HH:mm).");
        return null;
    }

    private static string Hm(TimeSpan t) => t.ToString(@"hh\:mm", CultureInfo.InvariantCulture);

    private static CalendarEventDoc ToDoc(CalendarEvent e, string? flyer) => new()
    {
        Id = e.Proxy,
        Title = e.Title,
        Description = e.Description,
        Organizer = e.Organizer,
        Location = e.Location,
        Date = FacadeKit.Day(e.EventDate),
        Start = e.StartTime is { } s ? Hm(s) : null,
        End = e.EndTime is { } t ? Hm(t) : null,
        Status = e.Status,
        DecisionNote = e.DecisionNote,
        FlyerId = flyer,
        Series = e.SeriesKey?.ToString("D"),
        Recurrence = e.Recurrence,
        ProposedBy = e.ProposedBy,
        DecidedBy = e.DecidedBy,
        Decided = e.DecidedDate is { } d ? FacadeKit.Ms(d) : null,
        Updated = FacadeKit.Ms(e.ModifiedDate),
    };
}
