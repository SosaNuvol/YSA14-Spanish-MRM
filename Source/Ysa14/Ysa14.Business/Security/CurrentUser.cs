namespace Ysa14.Business.Security;

/// <summary>Roles stored in YSA.AppUsers.Role.</summary>
public static class Roles
{
    /// <summary>Everything an Admin can do, plus managing YSA.AppUsers (who is an admin).</summary>
    public const string SuperAdmin = "SuperAdmin";

    /// <summary>Bishopric and clerks: read and edit everything.</summary>
    public const string Admin = "Admin";

    /// <summary>Like Admin (read and edit everything) except callings: no callings board, no calling or catalog changes.
    /// Sees current callings the way a Member does (the ward directory).</summary>
    public const string Leader = "Leader";

    /// <summary>Listed in YSA.AppUsers as Member (or, while Access:RequireListed is off, anyone Access lets in): the ward directory only.</summary>
    public const string Member = "Member";

    /// <summary>
    /// Signed in through Cloudflare Access but not on the access list (no active YSA.AppUsers row) while
    /// Access:RequireListed is on. Never stored; may only call GET /api/me, which tells the page to show "ask the bishopric".
    /// </summary>
    public const string None = "None";

    /// <summary>
    /// Who may see and edit the sacrament meeting program (Programa tab): leaders prepare it during the week, the
    /// bishopric (SuperAdmin) reviews and approves it on Sunday. Clerks (Admin) help prepare it.
    /// </summary>
    public static readonly string[] ProgramEditors = [SuperAdmin, Admin, Leader];

    /// <summary>
    /// Who may see and keep the bishop's appointments (Citas tab): the bishopric and the clerks and secretaries. Not
    /// Leaders: the list says who meets the bishop and why (counseling, ...).
    /// </summary>
    public static readonly string[] AppointmentEditors = [SuperAdmin, Admin];
}

/// <summary>Claim types the host puts on the signed-in principal.</summary>
public static class Ysa14Claims
{
    public const string Email = "email";
    public const string Role = "ysa14_role";
    public const string UserKey = "ysa14_user_key";
    /// <summary>"1" when YSA.AppUsers.CanReadNotes is set (and the role is SuperAdmin).</summary>
    public const string Notes = "ysa14_notes";
}

/// <summary>The person making the current request.</summary>
public interface ICurrentUser
{
    /// <summary>Lower-case email Cloudflare Access verified.</summary>
    string Email { get; }

    /// <summary><see cref="Roles.SuperAdmin"/>, <see cref="Roles.Admin"/>, <see cref="Roles.Leader"/>, <see cref="Roles.Member"/> or <see cref="Roles.None"/>.</summary>
    string Role { get; }

    /// <summary>YSA.AppUsers.UserKey, or null for a signed-in email that has no AppUsers row.</summary>
    Guid? UserKey { get; }

    /// <summary>SuperAdmin, Admin or Leader: may read and edit everything except where <see cref="CanManageCallings"/> applies.</summary>
    bool IsAdmin { get; }

    /// <summary>SuperAdmin or Admin: the callings board and the calling catalog. Leaders may not.</summary>
    bool CanManageCallings { get; }

    /// <summary>May manage YSA.AppUsers.</summary>
    bool IsSuperAdmin { get; }

    /// <summary>One of <see cref="Roles.ProgramEditors"/>: may see and edit sacrament meeting programs. Only a SuperAdmin approves.</summary>
    bool CanEditPrograms { get; }

    /// <summary>One of <see cref="Roles.AppointmentEditors"/>: may see and keep the bishop's appointments.</summary>
    bool CanManageAppointments { get; }

    /// <summary>
    /// A SuperAdmin with YSA.AppUsers.CanReadNotes: may read and write the bishop's private notes (YSA.MemberNotes),
    /// and give that access to someone else.
    /// </summary>
    bool CanReadNotes { get; }
}

/// <summary>A fixed <see cref="ICurrentUser"/> (tests, background work).</summary>
public sealed record StaticCurrentUser(string Email, string Role, Guid? UserKey, bool Notes = false) : ICurrentUser
{
    public bool IsAdmin => Role is Roles.Admin or Roles.SuperAdmin or Roles.Leader;
    public bool CanManageCallings => Role is Roles.Admin or Roles.SuperAdmin;
    public bool IsSuperAdmin => Role == Roles.SuperAdmin;
    public bool CanEditPrograms => Roles.ProgramEditors.Contains(Role);
    public bool CanManageAppointments => Roles.AppointmentEditors.Contains(Role);
    public bool CanReadNotes => Notes && Role == Roles.SuperAdmin;
}

/// <summary>What <c>GET /api/me</c> returns.</summary>
/// <param name="Notes">May read the bishop's private notes.</param>
public sealed record MeDto(string Email, string Role, bool Notes = false);

/// <summary>An AppUsers lookup result. <paramref name="Listed"/>: the email has an active YSA.AppUsers row. <paramref name="Notes"/>: YSA.AppUsers.CanReadNotes.</summary>
public sealed record AppUserAccess(string Role, Guid? UserKey, bool Listed = false, bool Notes = false);
