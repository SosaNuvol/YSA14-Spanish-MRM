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

/// <summary>One of the bishop's private notes (YSA.MemberNotes).</summary>
public sealed class MemberNoteDoc
{
    public string Id { get; set; } = "";
    /// <summary>
    /// profile (a member's personal information, one per member), note (a dated note about a member), appointment
    /// (notes from an appointment, one per appointment) or goals (the member's goals, one per member, which the member
    /// reads too). Fixed once the note exists.
    /// </summary>
    public string? Kind { get; set; }
    /// <summary>
    /// Member proxy. Required for profile and note. For an appointment's notes it is sent back as the appointment's
    /// member (read only; empty when the appointment is with someone not on the roster).
    /// </summary>
    public string? MemberId { get; set; }
    /// <summary>Appointment proxy, for Kind appointment.</summary>
    public string? AppointmentId { get; set; }
    /// <summary>"yyyy-MM-dd". Default today; for an appointment, its date.</summary>
    public string? Date { get; set; }
    /// <summary>Markdown. The page escapes it; it is never HTML.</summary>
    public string? Body { get; set; }
    public long? Updated { get; set; }
    /// <summary>
    /// Kind goals, read only: the email that reads them besides the bishop. The API sets it from the member's email
    /// each time the bishop saves the goals; empty when the member has no email (then only the bishop sees them).
    /// </summary>
    public string? ShareEmail { get; set; }
}

/// <summary>
/// A member's follow up (YSA.MemberNotes, Kind followup, one per member): what the bishopric still has to do with them,
/// so the counselors can take the follow-up appointments. The bishop and the counselors (every SuperAdmin) read and
/// change it (GET/PUT /api/member-followups); never secretaries, Leaders or the member.
/// </summary>
public sealed class MemberFollowUpDoc
{
    /// <summary>The member's proxy (YSME:...).</summary>
    public string MemberId { get; set; } = "";
    /// <summary>Markdown. The page escapes it; it is never HTML.</summary>
    public string? Body { get; set; }
    public long? Updated { get; set; }
}

/// <summary>A member's goals, as the bishopric reads them (GET /api/member-goals): read only.</summary>
public sealed class MemberGoalsDoc
{
    /// <summary>The member's proxy (YSME:...).</summary>
    public string MemberId { get; set; } = "";
    /// <summary>Markdown. The page escapes it; it is never HTML.</summary>
    public string? Body { get; set; }
    public long? Updated { get; set; }
}

/// <summary>A member's goals, as the member sees them (GET /api/my-goals).</summary>
public sealed class MyGoalsDoc
{
    /// <summary>The member's name, as the roster has it.</summary>
    public string Name { get; set; } = "";
    /// <summary>Markdown. The page escapes it; it is never HTML.</summary>
    public string? Body { get; set; }
    public long? Updated { get; set; }
}

/// <summary>
/// The bishop's private notes: personal information per member, dated notes, and notes from appointments. Only a
/// SuperAdmin with YSA.AppUsers.CanReadNotes reads or writes them; everyone else gets 403, secretaries included.
/// </summary>
public interface IMemberNotesFacade
{
    Task<DSMEnvelope<List<MemberNoteDoc>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, MemberNoteDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The goals the bishop shares with the signed-in person: the goals whose ShareEmail is their verified email.
    /// Anyone signed in may ask; each person only ever gets their own. Empty when there are none.
    /// </summary>
    Task<DSMEnvelope<List<MyGoalsDoc>>> MineAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Every member's goals, read only, for the bishopric (every SuperAdmin: the bishop and his counselors), so the
    /// counselors see them too. Never the other notes. Only the bishop (CanReadNotes) changes goals.
    /// </summary>
    Task<DSMEnvelope<List<MemberGoalsDoc>>> GoalsAsync(CancellationToken cancellationToken = default);

    /// <summary>Every member's follow up, for the bishopric (every SuperAdmin).</summary>
    Task<DSMEnvelope<List<MemberFollowUpDoc>>> FollowUpsAsync(CancellationToken cancellationToken = default);

    /// <summary>Set one member's follow up (the bishopric). An empty body keeps the row, empty.</summary>
    Task<DSMEnvelope<SavedDto>> SaveFollowUpAsync(string memberId, MemberFollowUpDoc doc, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class MemberNotesFacade(IUnitOfWork uow, ICurrentUser user) : IMemberNotesFacade
{
    public static readonly string[] Kinds = ["profile", "note", "appointment", "goals", "followup"];
    /// <summary>Kinds that are one per member.</summary>
    public static readonly string[] OnePerMember = ["profile", "goals", "followup"];
    public const int BodyMax = 20000;

    private static DSMEnvelope<T> NotAllowed<T>(DSMEnvelope<T> envelope) =>
        envelope.Fail(NVL9.DSM.Core.Codes.DSMEnvelopeCodeEnum.API_DATABASE_03022, "Only the bishop can see or change these notes.");

    public Task<DSMEnvelope<List<MemberNoteDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<MemberNoteDoc>>(nameof(MemberNotesFacade), async envelope =>
        {
            if (!user.CanReadNotes) return NotAllowed(envelope);
            var rows = await uow.MemberNotes.Query().Where(n => n.IsActive)
                .Select(n => new
                {
                    n,
                    MemberProxy = n.Member != null ? n.Member.Proxy
                        : n.Appointment != null && n.Appointment.Member != null ? n.Appointment.Member.Proxy : null,
                    AppointmentProxy = n.Appointment != null ? n.Appointment.Proxy : null,
                })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows
                .OrderByDescending(r => r.n.NoteDate).ThenByDescending(r => r.n.ModifiedDate)
                .Select(r => new MemberNoteDoc
                {
                    Id = r.n.Proxy,
                    Kind = r.n.Kind,
                    MemberId = r.MemberProxy,
                    AppointmentId = r.AppointmentProxy,
                    Date = FacadeKit.Day(r.n.NoteDate),
                    Body = r.n.Body,
                    Updated = FacadeKit.Ms(r.n.ModifiedDate),
                    ShareEmail = r.n.Kind == "goals" ? r.n.ShareEmail : null,
                }).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, MemberNoteDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(MemberNotesFacade), async envelope =>
        {
            if (!user.CanReadNotes) return NotAllowed(envelope);
            if (!ProxyIds.IsValid(id, ProxyIds.MemberNote)) return envelope.Invalid("id", "Not a note id.");

            var row = await uow.MemberNotes.Query(asNoTracking: false).FirstOrDefaultAsync(n => n.Proxy == id, cancellationToken);
            if (row is not null && !row.IsActive) return envelope.NotFound("Note");

            var errors = new ValidationErrorCollector();
            var kind = row?.Kind ?? errors.OneOf(doc.Kind, "kind", "note", Kinds);
            if (row is not null && !string.IsNullOrEmpty(doc.Kind) && doc.Kind != row.Kind)
                errors.AddError("kind", "A note can not change its kind.");
            // Keep the line breaks; only trim the ends.
            var body = errors.Text(doc.Body?.Replace("\r\n", "\n"), "body", BodyMax);
            var date = errors.Date(doc.Date, "date");

            int? memberId = null, appointmentId = null;
            if (kind == "appointment")
            {
                if (string.IsNullOrEmpty(doc.AppointmentId)) errors.AddError("appointmentId", "appointmentId is required.");
                else
                {
                    var appt = await uow.Appointments.Query().Where(a => a.Proxy == doc.AppointmentId && a.IsActive)
                        .Select(a => new { a.AppointmentID, a.AppointmentDate }).FirstOrDefaultAsync(cancellationToken);
                    if (appt is null) errors.AddError("appointmentId", "That appointment does not exist.");
                    else
                    {
                        appointmentId = appt.AppointmentID;
                        if (row is not null && row.AppointmentId != appointmentId)
                            errors.AddError("appointmentId", "A note can not move to another appointment.");
                        date ??= appt.AppointmentDate;
                        if (row is null && await uow.MemberNotes.Query().AnyAsync(n => n.IsActive && n.Kind == "appointment" && n.AppointmentId == appointmentId, cancellationToken))
                            errors.AddError("appointmentId", "That appointment already has notes.");
                    }
                }
            }
            else
            {
                memberId = await Lookups.MemberIdAsync(uow, errors, doc.MemberId, cancellationToken);
                if (memberId is null && !errors.GetErrors().ContainsKey("memberId")) errors.AddError("memberId", "memberId is required.");
                if (row is not null && memberId is not null && memberId != row.MemberId)
                    errors.AddError("memberId", "A note can not move to another member.");
                if (OnePerMember.Contains(kind) && row is null && memberId is not null &&
                    await uow.MemberNotes.Query().AnyAsync(n => n.IsActive && n.Kind == kind && n.MemberId == memberId, cancellationToken))
                    errors.AddError("memberId", kind switch
                    {
                        "goals" => "That member already has goals; change them instead.",
                        "followup" => "That member already has a follow up; change it instead.",
                        _ => "That member already has personal information; change it instead.",
                    });
            }
            if (errors.HasErrors()) return envelope.Invalid(errors);

            if (row is null)
            {
                row = new MemberNote { Proxy = id, PartKey = ProxyIds.PartKeyOf(id), Kind = kind };
                await uow.MemberNotes.AddAsync(row, cancellationToken);
            }
            row.MemberId = memberId;
            row.AppointmentId = appointmentId;
            row.NoteDate = date ?? (row.MemberNoteID == 0 ? DateTime.Today : row.NoteDate);
            row.Body = body;
            // Goals: only the member's email as the roster has it now reads them. Taken again on every save by the
            // bishop, never sent by the page, so nobody else (a secretary who edits a member's email) can point them
            // at another address without the bishop saving them again and seeing it.
            if (kind == "goals")
            {
                var email = await uow.Members.Query().Where(m => m.MemberID == memberId).Select(m => m.Email).FirstOrDefaultAsync(cancellationToken);
                row.ShareEmail = NormalizeEmail(email);
            }

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    /// <summary>Lower case and trimmed, or null when it is not an email.</summary>
    public static string? NormalizeEmail(string? email)
    {
        var e = email?.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(e) || !e.Contains('@') ? null : e;
    }

    public Task<DSMEnvelope<List<MyGoalsDoc>>> MineAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<MyGoalsDoc>>(nameof(MemberNotesFacade), async envelope =>
        {
            var email = NormalizeEmail(user.Email);
            if (email is null || user.Role == Roles.None) return envelope.Succeed([]);
            var rows = await uow.MemberNotes.Query()
                .Where(n => n.IsActive && n.Kind == "goals" && n.ShareEmail == email && n.Member != null && n.Member.IsActive)
                .Select(n => new { n.Body, n.ModifiedDate, n.Member!.GivenNames, n.Member.Surnames, n.Member.PreferredName })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows
                .Where(r => !string.IsNullOrWhiteSpace(r.Body))
                .Select(r => new MyGoalsDoc
                {
                    Name = $"{(string.IsNullOrWhiteSpace(r.PreferredName) ? r.GivenNames : r.PreferredName)} {r.Surnames}".Trim(),
                    Body = r.Body,
                    Updated = FacadeKit.Ms(r.ModifiedDate),
                }).ToList());
        });

    public Task<DSMEnvelope<List<MemberGoalsDoc>>> GoalsAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<MemberGoalsDoc>>(nameof(MemberNotesFacade), async envelope =>
        {
            if (!user.IsSuperAdmin)
                return envelope.Fail(NVL9.DSM.Core.Codes.DSMEnvelopeCodeEnum.API_DATABASE_03022, "Only the bishopric can see members' goals.");
            var rows = await uow.MemberNotes.Query()
                .Where(n => n.IsActive && n.Kind == "goals" && n.Member != null && n.Member.IsActive)
                .Select(n => new { n.Body, n.ModifiedDate, n.Member!.Proxy })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows
                .Where(r => !string.IsNullOrWhiteSpace(r.Body))
                .Select(r => new MemberGoalsDoc { MemberId = r.Proxy, Body = r.Body, Updated = FacadeKit.Ms(r.ModifiedDate) })
                .ToList());
        });

    private static DSMEnvelope<T> NotBishopric<T>(DSMEnvelope<T> envelope) =>
        envelope.Fail(NVL9.DSM.Core.Codes.DSMEnvelopeCodeEnum.API_DATABASE_03022, "Only the bishopric can see or change a member's follow up.");

    public Task<DSMEnvelope<List<MemberFollowUpDoc>>> FollowUpsAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<MemberFollowUpDoc>>(nameof(MemberNotesFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return NotBishopric(envelope);
            var rows = await uow.MemberNotes.Query()
                .Where(n => n.IsActive && n.Kind == "followup" && n.Member != null && n.Member.IsActive)
                .Select(n => new { n.Body, n.ModifiedDate, n.Member!.Proxy })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows
                .Select(r => new MemberFollowUpDoc { MemberId = r.Proxy, Body = r.Body, Updated = FacadeKit.Ms(r.ModifiedDate) })
                .ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveFollowUpAsync(string memberId, MemberFollowUpDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(MemberNotesFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return NotBishopric(envelope);
            var errors = new ValidationErrorCollector();
            var body = errors.Text(doc.Body?.Replace("\r\n", "\n"), "body", BodyMax);
            var mid = await Lookups.MemberIdAsync(uow, errors, memberId, cancellationToken);
            if (mid is null && !errors.GetErrors().ContainsKey("memberId")) errors.AddError("memberId", "memberId is required.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.MemberNotes.Query(asNoTracking: false)
                .FirstOrDefaultAsync(n => n.IsActive && n.Kind == "followup" && n.MemberId == mid, cancellationToken);
            if (row is null)
            {
                var id = ProxyIds.New(ProxyIds.MemberNote);
                row = new MemberNote { Proxy = id, PartKey = ProxyIds.PartKeyOf(id), Kind = "followup", MemberId = mid, NoteDate = DateTime.Today };
                await uow.MemberNotes.AddAsync(row, cancellationToken);
            }
            row.Body = body;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MemberNotesFacade), async envelope =>
        {
            if (!user.CanReadNotes) return NotAllowed(envelope);
            var row = await uow.MemberNotes.Query(asNoTracking: false).FirstOrDefaultAsync(n => n.Proxy == id && n.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Note");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });
}
