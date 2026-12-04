using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;
using Ysa14.Business.Security;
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
}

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
}

/// <inheritdoc />
public sealed class AppUsersFacade(IUnitOfWork uow, ICurrentUser user, IMemoryCache cache) : IAppUsersFacade
{
    private static readonly string[] AllRoles = [Roles.SuperAdmin, Roles.Admin, Roles.Leader, Roles.Member];

    private static AppUserDoc ToDoc(AppUser u) => new()
    {
        Email = u.Email,
        DisplayName = u.DisplayName,
        Role = u.Role,
        Active = u.IsActive,
        LastSignIn = u.LastSignInDate?.ToUnixTimeMilliseconds(),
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
            if (row is null)
            {
                row = new AppUser { Email = email!, UserKey = Guid.NewGuid() };
                await uow.AppUsers.AddAsync(row, cancellationToken);
            }
            row.DisplayName = name;
            row.Role = role;
            row.IsActive = doc.Active ?? true;
            await uow.SaveChangesAsync(cancellationToken);
            cache.Remove("ysa14-access:" + email);
            return envelope.Succeed(ToDoc(row));
        });

    public Task<DSMEnvelope<bool>> DeactivateAsync(string email, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(AppUsersFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            var normalized = (email ?? "").Trim().ToLowerInvariant();
            if (normalized == user.Email) return envelope.Invalid("email", "You can not deactivate yourself.");
            var row = await uow.AppUsers.Query(asNoTracking: false).FirstOrDefaultAsync(u => u.Email == normalized && u.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("User");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            cache.Remove("ysa14-access:" + normalized);
            return envelope.Succeed(true);
        });
}
