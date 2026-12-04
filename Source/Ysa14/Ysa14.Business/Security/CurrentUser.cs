namespace Ysa14.Business.Security;

/// <summary>Roles stored in YSA.AppUsers.Role.</summary>
public static class Roles
{
    /// <summary>Everything an Admin can do, plus managing YSA.AppUsers (who is an admin).</summary>
    public const string SuperAdmin = "SuperAdmin";

    /// <summary>Bishopric and clerks: read and edit everything.</summary>
    public const string Admin = "Admin";

    /// <summary>Listed in YSA.AppUsers as Member (or, while Access:RequireListed is off, anyone Access lets in): the ward directory only.</summary>
    public const string Member = "Member";

    /// <summary>
    /// Signed in through Cloudflare Access but not on the access list (no active YSA.AppUsers row) while
    /// Access:RequireListed is on. Never stored; may only call GET /api/me, which tells the page to show "ask the bishopric".
    /// </summary>
    public const string None = "None";
}

/// <summary>Claim types the host puts on the signed-in principal.</summary>
public static class Ysa14Claims
{
    public const string Email = "email";
    public const string Role = "ysa14_role";
    public const string UserKey = "ysa14_user_key";
}

/// <summary>The person making the current request.</summary>
public interface ICurrentUser
{
    /// <summary>Lower-case email Cloudflare Access verified.</summary>
    string Email { get; }

    /// <summary><see cref="Roles.SuperAdmin"/>, <see cref="Roles.Admin"/>, <see cref="Roles.Member"/> or <see cref="Roles.None"/>.</summary>
    string Role { get; }

    /// <summary>YSA.AppUsers.UserKey, or null for a signed-in email that has no AppUsers row.</summary>
    Guid? UserKey { get; }

    /// <summary>Admin or SuperAdmin: may read and edit everything.</summary>
    bool IsAdmin { get; }

    /// <summary>May manage YSA.AppUsers.</summary>
    bool IsSuperAdmin { get; }
}

/// <summary>A fixed <see cref="ICurrentUser"/> (tests, background work).</summary>
public sealed record StaticCurrentUser(string Email, string Role, Guid? UserKey) : ICurrentUser
{
    public bool IsAdmin => Role is Roles.Admin or Roles.SuperAdmin;
    public bool IsSuperAdmin => Role == Roles.SuperAdmin;
}

/// <summary>What <c>GET /api/me</c> returns.</summary>
public sealed record MeDto(string Email, string Role);

/// <summary>An AppUsers lookup result. <paramref name="Listed"/>: the email has an active YSA.AppUsers row.</summary>
public sealed record AppUserAccess(string Role, Guid? UserKey, bool Listed = false);
