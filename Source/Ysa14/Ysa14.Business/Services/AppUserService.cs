using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Ysa14.Business.Security;
using Ysa14.Data.Repository;

namespace Ysa14.Business.Services;

/// <summary>
/// Maps a signed-in email to its role through YSA.AppUsers. An email that is not listed (or is deactivated) comes back
/// as an unlisted Member; the sign-in handler turns that into <see cref="Roles.None"/> when Access:RequireListed is on.
/// </summary>
// A role change takes up to a minute to apply (the cache below).
public interface IAppUserService
{
    Task<AppUserAccess> GetAccessAsync(string email, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class AppUserService(Ysa14DbContext db, IMemoryCache cache) : IAppUserService
{
    // Short, so a role change in YSA.AppUsers takes effect within a minute without a restart.
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(1);

    public async Task<AppUserAccess> GetAccessAsync(string email, CancellationToken cancellationToken = default)
    {
        var key = "ysa14-access:" + email.Trim().ToLowerInvariant();
        if (cache.TryGetValue(key, out AppUserAccess? cached) && cached is not null) return cached;

        var normalized = email.Trim().ToLowerInvariant();
        var row = await db.AppUsers.AsNoTracking()
            .Where(u => u.Email == normalized && u.IsActive)
            .Select(u => new { u.Role, u.UserKey, u.CanReadNotes, u.AppointmentHost })
            .FirstOrDefaultAsync(cancellationToken);

        var access = row is null
            ? new AppUserAccess(Roles.Member, null, Listed: false)
            : new AppUserAccess(row.Role is Roles.Admin or Roles.SuperAdmin or Roles.Leader ? row.Role : Roles.Member, row.UserKey, Listed: true,
                Notes: row.CanReadNotes && row.Role == Roles.SuperAdmin,
                Host: Roles.AppointmentHostRoles.Contains(row.Role) ? row.AppointmentHost : null);

        cache.Set(key, access, CacheFor);
        return access;
    }
}
