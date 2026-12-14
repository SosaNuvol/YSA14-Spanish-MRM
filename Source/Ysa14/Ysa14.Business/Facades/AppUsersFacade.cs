using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;
using Ysa14.Business.Security;
using Ysa14.Business.Services;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>An entry of YSA.AppUsers as the API shows it.</summary>
public sealed class AppUserDoc
{
    public string Email { get; set; } = "";
    public string? DisplayName { get; set; }
    /// <summary>SuperAdmin, Admin, Leader or Member.</summary>
    public string? Role { get; set; }
    public bool? Active { get; set; }
    public long? LastSignIn { get; set; }
    /// <summary>
    /// May read the bishop's private notes (YSA.AppUsers.CanReadNotes; SuperAdmins only). Unchanged when empty. Only
    /// someone who has it can change it.
    /// </summary>
    public bool? Notes { get; set; }
    /// <summary>
    /// Receives appointments as a counselor: counselor1, counselor2, or empty for nobody (YSA.AppUsers.AppointmentHost).
    /// Only for SuperAdmin, Admin and Leader. Unchanged when null; "" clears it. Giving a code to one person takes it
    /// from whoever had it.
    /// </summary>
    public string? Host { get; set; }
    /// <summary>
    /// Sees the Mentoría tab, read only (YSA.AppUsers.CanSeeMentorship): the ward mission leader. Unchanged when null.
    /// The bishopric (SuperAdmin) sees it anyway.
    /// </summary>
    public bool? Mentorship { get; set; }
    /// <summary>
    /// Answer only: what happened to the sign-in invitation this save sent (NOAH identity server): sent, exists (they
    /// already had a password and can sign in), failed, or null when none was sent.
    /// </summary>
    public string? Invitation { get; set; }
}

/// <summary>Result of inviting everyone on the access list.</summary>
public sealed record InviteAllResult(int Sent, int Exists, int Failed);

/// <summary>
/// Who may use the app and with which role (YSA.AppUsers). SuperAdmins only: in the page they are the bishopric, the
/// only people who manage access. Inactive rows are people who were removed or who signed in and are waiting to be let in.
/// </summary>
public interface IAppUsersFacade
{
    Task<DSMEnvelope<List<AppUserDoc>>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Add a person or change their name or role, by email.</summary>
    Task<DSMEnvelope<AppUserDoc>> SaveAsync(AppUserDoc doc, CancellationToken cancellationToken = default);

    /// <summary>Remove a person's access (deactivate). Applies within a minute; while Access:RequireListed is off they keep the directory.</summary>
    Task<DSMEnvelope<bool>> DeactivateAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Send (again) the sign-in invitation to an active person on the list. Answers sent, exists or failed.</summary>
    Task<DSMEnvelope<string>> InviteAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Send the sign-in invitation to every active person on the list (moving everyone to NOAH sign-in).</summary>
    Task<DSMEnvelope<InviteAllResult>> InviteAllAsync(CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class AppUsersFacade(IUnitOfWork uow, ICurrentUser user, IMemoryCache cache, IIdentityInvitations invitations)
    : IAppUsersFacade
{
    private static readonly string[] AllRoles = [Roles.SuperAdmin, Roles.Admin, Roles.Leader, Roles.Member];

    private static AppUserDoc ToDoc(AppUser u) => new()
    {
        Email = u.Email,
        DisplayName = u.DisplayName,
        Role = u.Role,
        Active = u.IsActive,
        LastSignIn = u.LastSignInDate?.ToUnixTimeMilliseconds(),
        Notes = u.CanReadNotes,
        Host = u.AppointmentHost ?? "",
        Mentorship = u.CanSeeMentorship,
    };

    public Task<DSMEnvelope<List<AppUserDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<AppUserDoc>>(nameof(AppUsersFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            var rows = await uow.AppUsers.Query().OrderBy(u => u.Email).ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(ToDoc).ToList());
        });

    public Task<DSMEnvelope<AppUserDoc>> SaveAsync(AppUserDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<AppUserDoc>(nameof(AppUsersFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();

            var errors = new ValidationErrorCollector();
            var email = errors.Text(doc.Email, "email", 254, required: true)?.ToLowerInvariant();
            if (email is not null && !email.Contains('@')) errors.AddError("email", "email is not an email address.");
            var name = errors.Text(doc.DisplayName, "displayName", 150);
            var role = errors.OneOf(doc.Role, "role", Roles.Member, AllRoles);
            if (email == user.Email && role != Roles.SuperAdmin)
                errors.AddError("role", "You can not remove your own SuperAdmin role.");
            if (email == user.Email && doc.Active == false)
                errors.AddError("active", "You can not deactivate yourself.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.AppUsers.Query(asNoTracking: false).FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

            // The bishop's private notes: only someone who reads them can give or take that access, or change the
            // role of someone who has it. Nobody takes it from themselves.
            var notes = doc.Notes ?? row?.CanReadNotes ?? false;
            if (notes != (row?.CanReadNotes ?? false))
            {
                if (!user.CanReadNotes) errors.AddError("notes", "Only someone with access to the bishop's notes can change it.");
                else if (email == user.Email && !notes) errors.AddError("notes", "You can not remove your own access to the notes.");
                else if (notes && role != Roles.SuperAdmin) errors.AddError("notes", "Only a SuperAdmin can read the bishop's notes.");
            }
            string? host = doc.Host is null ? row?.AppointmentHost : doc.Host.Trim();
            if (string.IsNullOrEmpty(host)) host = null;
            else if (!AppointmentHosts.All.Contains(host))
                errors.AddError("host", $"host must be one of: {string.Join(", ", AppointmentHosts.All)}, or empty.");
            else if (!Roles.AppointmentHostRoles.Contains(role) && doc.Host is not null)
                errors.AddError("host", "Only a SuperAdmin, an Admin or a Leader can receive appointments.");
            if (row is { CanReadNotes: true } && !user.CanReadNotes && (role != row.Role || doc.Active == false))
                errors.AddError("role", "Only someone with access to the bishop's notes can change this person's role.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            // Someone added or let back in gets a sign-in invitation (when invitations are set up).
            var invite = row is null || !row.IsActive;
            if (row is null)
            {
                row = new AppUser { Email = email!, UserKey = Guid.NewGuid() };
                await uow.AppUsers.AddAsync(row, cancellationToken);
            }
            row.DisplayName = name;
            row.Role = role;
            row.IsActive = doc.Active ?? true;
            // Leaving SuperAdmin ends the access to the notes.
            row.CanReadNotes = notes && role == Roles.SuperAdmin;
            // A role that can not receive appointments, or a removed person, gives up the counselor code.
            if (host is not null && (!Roles.AppointmentHostRoles.Contains(role!) || !row.IsActive)) host = null;
            List<AppUser> others = host is null ? new() : await uow.AppUsers.Query(asNoTracking: false)
                .Where(u => u.AppointmentHost == host && u.Email != email).ToListAsync(cancellationToken);
            foreach (var other in others) other.AppointmentHost = null;
            if (others.Count > 0) await uow.SaveChangesAsync(cancellationToken);
            row.AppointmentHost = host;
            if (doc.Mentorship is { } m) row.CanSeeMentorship = m;
            await uow.SaveChangesAsync(cancellationToken);
            cache.Remove("ysa14-access:" + email);
            foreach (var other in others) cache.Remove("ysa14-access:" + other.Email);
            var saved = ToDoc(row);
            if (invite && row.IsActive && invitations.Enabled)
                saved.Invitation = Code(await invitations.InviteAsync(row.Email, row.DisplayName, cancellationToken));
            return envelope.Succeed(saved);
        });

    public Task<DSMEnvelope<bool>> DeactivateAsync(string email, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(AppUsersFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            var normalized = (email ?? "").Trim().ToLowerInvariant();
            if (normalized == user.Email) return envelope.Invalid("email", "You can not deactivate yourself.");
            var row = await uow.AppUsers.Query(asNoTracking: false).FirstOrDefaultAsync(u => u.Email == normalized && u.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("User");
            if (row.CanReadNotes && !user.CanReadNotes)
                return envelope.Invalid("email", "Only someone with access to the bishop's notes can remove this person.");
            row.IsActive = false;
            row.AppointmentHost = null;
            await uow.SaveChangesAsync(cancellationToken);
            cache.Remove("ysa14-access:" + normalized);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<string>> InviteAsync(string email, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<string>(nameof(AppUsersFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            if (!invitations.Enabled) return envelope.Invalid("email", "Sign-in invitations are not set up on the API.");
            var normalized = (email ?? "").Trim().ToLowerInvariant();
            var row = await uow.AppUsers.Query().FirstOrDefaultAsync(u => u.Email == normalized && u.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("User");
            return envelope.Succeed(Code(await invitations.InviteAsync(row.Email, row.DisplayName, cancellationToken)) ?? "failed");
        });

    public Task<DSMEnvelope<InviteAllResult>> InviteAllAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<InviteAllResult>(nameof(AppUsersFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            if (!invitations.Enabled) return envelope.Invalid("email", "Sign-in invitations are not set up on the API.");
            var rows = await uow.AppUsers.Query().Where(u => u.IsActive).OrderBy(u => u.Email).ToListAsync(cancellationToken);
            // A few at a time: each one sends an email, and the whole call must finish well within the proxy's timeout.
            using var gate = new SemaphoreSlim(4);
            var outcomes = await Task.WhenAll(rows.Select(async row =>
            {
                await gate.WaitAsync(cancellationToken);
                try
                {
                    return await invitations.InviteAsync(row.Email, row.DisplayName, cancellationToken);
                }
                finally
                {
                    gate.Release();
                }
            }));
            return envelope.Succeed(new InviteAllResult(
                outcomes.Count(o => o == InvitationOutcome.Sent),
                outcomes.Count(o => o == InvitationOutcome.AlreadyHasPassword),
                outcomes.Count(o => o is not (InvitationOutcome.Sent or InvitationOutcome.AlreadyHasPassword))));
        });

    private static string? Code(InvitationOutcome outcome) => outcome switch
    {
        InvitationOutcome.Sent => "sent",
        InvitationOutcome.AlreadyHasPassword => "exists",
        InvitationOutcome.Failed => "failed",
        _ => null,
    };
}
