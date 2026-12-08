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
    /// profile (a member's personal information, one per member), note (a dated note about a member) or appointment
    /// (notes from an appointment, one per appointment). Fixed once the note exists.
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
}

/// <inheritdoc />
public sealed class MemberNotesFacade(IUnitOfWork uow, ICurrentUser user) : IMemberNotesFacade
{
    public static readonly string[] Kinds = ["profile", "note", "appointment"];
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
                if (kind == "profile" && row is null && memberId is not null &&
                    await uow.MemberNotes.Query().AnyAsync(n => n.IsActive && n.Kind == "profile" && n.MemberId == memberId, cancellationToken))
                    errors.AddError("memberId", "That member already has personal information; change it instead.");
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
