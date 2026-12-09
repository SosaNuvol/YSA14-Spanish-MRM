namespace Ysa14.Business.Services;

/// <summary>What happened when the app asked the identity server (NOAH) to invite someone.</summary>
public enum InvitationOutcome
{
    /// <summary>Invitations are not set up (Noah:InviteClientId / Noah:InviteClientSecret).</summary>
    Disabled,

    /// <summary>The person got an email with a link to set their password.</summary>
    Sent,

    /// <summary>The person already has a NOAH password; they were given access to the ward and can sign in now.</summary>
    AlreadyHasPassword,

    /// <summary>The identity server refused or could not be reached (the API log says why).</summary>
    Failed,
}

/// <summary>
/// Gives people a sign-in at the identity server (NOAH): creates the account if needed, adds it to the ward's tenant, and
/// emails a set-password link while the person has no password. Safe to repeat. Which role the person has in this app
/// stays in YSA.AppUsers.
/// </summary>
public interface IIdentityInvitations
{
    bool Enabled { get; }

    Task<InvitationOutcome> InviteAsync(string email, string? displayName, CancellationToken cancellationToken = default);
}

/// <summary>Used when invitations are not set up.</summary>
public sealed class NoIdentityInvitations : IIdentityInvitations
{
    public bool Enabled => false;

    public Task<InvitationOutcome> InviteAsync(string email, string? displayName, CancellationToken cancellationToken = default) =>
        Task.FromResult(InvitationOutcome.Disabled);
}
