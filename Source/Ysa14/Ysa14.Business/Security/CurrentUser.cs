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

    /// <summary>Who may receive appointments as a counselor (YSA.AppUsers.AppointmentHost).</summary>
    public static readonly string[] AppointmentHostRoles = [SuperAdmin, Admin, Leader];

    /// <summary>
    /// Who may put a photo on a member, change it or take it off: the bishopric and the clerks and secretaries. Not
    /// Leaders, and never Members (nobody uploads their own photo). Leaders still upload event flyers.
    /// </summary>
    public static readonly string[] MemberPhotoEditors = [SuperAdmin, Admin];

    /// <summary>
    /// Who sees a phone, email or address a member keeps private (YSA.Members.PhonePrivate, ...): the bishopric and the
    /// clerks and secretaries, who call and write to members. Not Leaders, and not other Members.
    /// </summary>
    public static readonly string[] PrivateContactReaders = [SuperAdmin, Admin];
}

/// <summary>The counselors who receive appointments (YSA.AppUsers.AppointmentHost). The bishop is the default (none).</summary>
public static class AppointmentHosts
{
    public const string Counselor1 = "counselor1";
    public const string Counselor2 = "counselor2";
    public static readonly string[] All = [Counselor1, Counselor2];
}

/// <summary>Claim types the host puts on the signed-in principal.</summary>
public static class Ysa14Claims
{
    public const string Email = "email";
    public const string Role = "ysa14_role";
    public const string UserKey = "ysa14_user_key";
    /// <summary>"1" when YSA.AppUsers.CanReadNotes is set (and the role is SuperAdmin).</summary>
    public const string Notes = "ysa14_notes";
    /// <summary>YSA.AppUsers.AppointmentHost (counselor1, counselor2) when the person receives appointments.</summary>
    public const string Host = "ysa14_host";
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

    /// <summary>One of <see cref="Roles.MemberPhotoEditors"/>: may upload, change or remove a member's photo.</summary>
    bool CanManageMemberPhotos => IsAdmin && Roles.MemberPhotoEditors.Contains(Role);

    /// <summary>One of <see cref="Roles.PrivateContactReaders"/>: sees and sets what members keep private.</summary>
    bool CanSeePrivateContact => IsAdmin && Roles.PrivateContactReaders.Contains(Role);

    /// <summary>One of <see cref="Roles.ProgramEditors"/>: may see and edit sacrament meeting programs. Only a SuperAdmin approves.</summary>
    bool CanEditPrograms { get; }

    /// <summary>One of <see cref="Roles.AppointmentEditors"/>: may see and keep the bishop's appointments.</summary>
    bool CanManageAppointments { get; }

    /// <summary>counselor1 or counselor2 when the person receives appointments (YSA.AppUsers.AppointmentHost); otherwise null.</summary>
    string? AppointmentHost { get; }

    /// <summary>May open the Citas tab: <see cref="CanManageAppointments"/>, or a counselor who receives appointments.</summary>
    bool CanSeeAppointments => CanManageAppointments || AppointmentHost is not null;

    /// <summary>
    /// A counselor sees and keeps only the appointments assigned to them. The bishop (<see cref="CanReadNotes"/>) and
    /// the clerks and secretaries (Admin) see them all.
    /// </summary>
    bool SeesOnlyOwnAppointments => AppointmentHost is not null && !CanReadNotes && Role != Roles.Admin;

    /// <summary>
    /// A SuperAdmin with YSA.AppUsers.CanReadNotes: may read and write the bishop's private notes (YSA.MemberNotes),
    /// and give that access to someone else.
    /// </summary>
    bool CanReadNotes { get; }
}

/// <summary>A fixed <see cref="ICurrentUser"/> (tests, background work).</summary>
public sealed record StaticCurrentUser(string Email, string Role, Guid? UserKey, bool Notes = false, string? Host = null) : ICurrentUser
{
    public bool IsAdmin => Role is Roles.Admin or Roles.SuperAdmin or Roles.Leader;
    public bool CanManageCallings => Role is Roles.Admin or Roles.SuperAdmin;
    public bool IsSuperAdmin => Role == Roles.SuperAdmin;
    public bool CanEditPrograms => Roles.ProgramEditors.Contains(Role);
    public bool CanManageAppointments => Roles.AppointmentEditors.Contains(Role);
    public bool CanReadNotes => Notes && Role == Roles.SuperAdmin;
    public string? AppointmentHost => Roles.AppointmentHostRoles.Contains(Role) ? Host : null;
}

/// <summary>What <c>GET /api/me</c> returns.</summary>
/// <param name="Notes">May read the bishop's private notes.</param>
/// <param name="Host">counselor1 or counselor2 when the person receives appointments.</param>
/// <param name="OwnAppointments">Sees only their own appointments (a counselor).</param>
/// <param name="Mentorship">Sees the Mentoría tab: the bishopric (SuperAdmin) and the mission leader (YSA.AppUsers.CanSeeMentorship).</param>
/// <param name="WhatsApp">WhatsApp is set up on the API and the person keeps appointments: Citas sends reminders from the ward's number.</param>
/// <param name="MemberPhotos">May upload, change or remove members' photos: the bishopric and the secretaries.</param>
/// <param name="PrivateContact">Sees and sets what members keep private (phone, email, address): the bishopric and the secretaries.</param>
public sealed record MeDto(string Email, string Role, bool Notes = false, string? Host = null, bool OwnAppointments = false, bool Mentorship = false,
    bool WhatsApp = false, bool MemberPhotos = false, bool PrivateContact = false);

/// <summary>An AppUsers lookup result. <paramref name="Listed"/>: the email has an active YSA.AppUsers row. <paramref name="Notes"/>: YSA.AppUsers.CanReadNotes.</summary>
public sealed record AppUserAccess(string Role, Guid? UserKey, bool Listed = false, bool Notes = false, string? Host = null);
