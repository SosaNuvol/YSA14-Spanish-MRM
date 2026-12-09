using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Ysa14.Business.Services;

namespace Ysa14.WebApi.Host.Authorization;

/// <summary>
/// Settings for signing in with the NOAH identity server (section "Noah"). The Worker signs people in there and sends
/// their access token as "Authorization: Bearer"; the API checks it and gives the email its role from YSA.AppUsers,
/// exactly as with a Cloudflare Access token.
/// </summary>
public sealed class NoahOptions
{
    public const string Section = "Noah";

    /// <summary>The identity server, e.g. https://identity.nuvol9.com (the token's issuer). Not secret.</summary>
    public string Authority { get; set; } = "";

    /// <summary>The API resource name the token must carry in aud.</summary>
    public string Audience { get; set; } = "ysa14-api";

    /// <summary>The ward's tenant at the identity server. Tokens for any other tenant are refused.</summary>
    public string TenantId { get; set; } = "";

    /// <summary>Client-credentials client with the IdentityServerApi scope, for invitations (Accesos). Not secret.</summary>
    public string InviteClientId { get; set; } = "";

    /// <summary>Its secret. IIS app pool variable Noah__InviteClientSecret or user-secrets; never in appsettings.</summary>
    public string InviteClientSecret { get; set; } = "";

    /// <summary>Where the invitation's "open the app" button goes.</summary>
    public string AppUrl { get; set; } = "https://ysa14.nuvol9.com/app";

    /// <summary>The role invitations grant at the identity server (must be one of its InvitableRoles).</summary>
    public string InviteRole { get; set; } = "ysa14-member";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Authority) && !string.IsNullOrWhiteSpace(Audience)
        && !string.IsNullOrWhiteSpace(TenantId);

    public bool CanInvite => IsConfigured && !string.IsNullOrWhiteSpace(InviteClientId) && !string.IsNullOrWhiteSpace(InviteClientSecret);

    public string Issuer => Authority.TrimEnd('/');
}

/// <summary>The identity server's signing keys (from its discovery document's jwks_uri), cached.</summary>
public interface INoahKeyStore
{
    Task<IReadOnlyList<SecurityKey>> GetKeysAsync(bool refresh, CancellationToken cancellationToken);
}

/// <inheritdoc />
public sealed class NoahKeyStore(IHttpClientFactory httpClientFactory, IOptions<NoahOptions> options, ILogger<NoahKeyStore> logger)
    : INoahKeyStore
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromHours(1);
    private static readonly TimeSpan MinRefresh = TimeSpan.FromMinutes(1);
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IReadOnlyList<SecurityKey> _keys = [];
    private DateTimeOffset _fetched = DateTimeOffset.MinValue;

    public async Task<IReadOnlyList<SecurityKey>> GetKeysAsync(bool refresh, CancellationToken cancellationToken)
    {
        var age = DateTimeOffset.UtcNow - _fetched;
        if (_keys.Count > 0 && age < CacheFor && (!refresh || age < MinRefresh)) return _keys;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            age = DateTimeOffset.UtcNow - _fetched;
            if (_keys.Count > 0 && age < CacheFor && (!refresh || age < MinRefresh)) return _keys;

            var http = httpClientFactory.CreateClient(nameof(NoahKeyStore));
            using var discovery = JsonDocument.Parse(
                await http.GetStringAsync(options.Value.Issuer + "/.well-known/openid-configuration", cancellationToken));
            var jwksUri = discovery.RootElement.GetProperty("jwks_uri").GetString()
                          ?? throw new InvalidOperationException("The identity server's discovery document has no jwks_uri.");
            _keys = new JsonWebKeySet(await http.GetStringAsync(jwksUri, cancellationToken)).GetSigningKeys().ToList();
            _fetched = DateTimeOffset.UtcNow;
            logger.LogInformation("Loaded {Count} NOAH identity server signing keys.", _keys.Count);
            return _keys;
        }
        finally
        {
            _lock.Release();
        }
    }
}

/// <summary>The checks for a NOAH access token. Public so the tests use the exact same rules.</summary>
public static class NoahTokens
{
    public static TokenValidationParameters Parameters(NoahOptions noah, IEnumerable<SecurityKey> keys) => new()
    {
        ValidIssuer = noah.Issuer,
        ValidAudience = noah.Audience,
        IssuerSigningKeys = keys,
        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
        RequireSignedTokens = true,
        RequireExpirationTime = true,
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ClockSkew = TimeSpan.FromMinutes(1),
    };

    /// <summary>
    /// The email of a validated token, or null when the token is for another tenant, has no email, or the email is not
    /// verified (a person only proves an email by setting their password from the invitation link).
    /// </summary>
    public static string? Email(IDictionary<string, object> claims, NoahOptions noah)
    {
        if (!claims.TryGetValue("tenant_id", out var tenant) || !string.Equals(tenant as string, noah.TenantId, StringComparison.Ordinal))
            return null;
        if (!claims.TryGetValue("email_verified", out var verified) || verified switch
            {
                bool b => !b,
                string s => !string.Equals(s, "true", StringComparison.OrdinalIgnoreCase),
                _ => true,
            })
            return null;
        return claims.TryGetValue("email", out var e) && e is string email && email.Contains('@') ? email : null;
    }
}

/// <summary>
/// Invites people at the NOAH identity server (POST /api/account/invite) with a client-credentials token. The token is
/// cached until a minute before it expires.
/// </summary>
public sealed class NoahInvitations(IHttpClientFactory httpClientFactory, IOptions<NoahOptions> options, ILogger<NoahInvitations> logger)
    : IIdentityInvitations
{
    private static readonly SemaphoreSlim Lock = new(1, 1);
    private static string? _token;
    private static DateTimeOffset _tokenExpires = DateTimeOffset.MinValue;

    public bool Enabled => options.Value.CanInvite;

    public async Task<InvitationOutcome> InviteAsync(string email, string? displayName, CancellationToken cancellationToken = default)
    {
        var noah = options.Value;
        if (!noah.CanInvite) return InvitationOutcome.Disabled;
        try
        {
            var token = await TokenAsync(noah, cancellationToken);
            var (first, last) = SplitName(displayName, email);
            using var request = new HttpRequestMessage(HttpMethod.Post, noah.Issuer + "/api/account/invite")
            {
                Content = JsonContent.Create(new InviteRequest(email, first, last, noah.TenantId, noah.InviteRole, noah.AppUrl)),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await httpClientFactory.CreateClient(nameof(NoahInvitations)).SendAsync(request, cancellationToken);
            var body = await response.Content.ReadFromJsonAsync<InviteResponse>(cancellationToken: cancellationToken);
            if (!response.IsSuccessStatusCode || body is not { Success: true })
            {
                logger.LogWarning("NOAH refused an invitation ({Status}): {Message} {Errors}", (int)response.StatusCode,
                    body?.Message, string.Join("; ", body?.Errors ?? []));
                return InvitationOutcome.Failed;
            }
            return body.InvitationSent ? InvitationOutcome.Sent : InvitationOutcome.AlreadyHasPassword;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            logger.LogError(ex, "Could not send a NOAH invitation.");
            return InvitationOutcome.Failed;
        }
    }

    /// <summary>"Ana María López" -> ("Ana", "María López"); no name -> the part of the email before the @.</summary>
    public static (string First, string Last) SplitName(string? displayName, string email)
    {
        var name = (displayName ?? "").Trim();
        if (name.Length == 0) return (email.Split('@')[0], "");
        var space = name.IndexOf(' ');
        return space < 0 ? (name, "") : (name[..space], name[(space + 1)..].Trim());
    }

    private async Task<string> TokenAsync(NoahOptions noah, CancellationToken cancellationToken)
    {
        if (_token is not null && DateTimeOffset.UtcNow < _tokenExpires) return _token;
        await Lock.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && DateTimeOffset.UtcNow < _tokenExpires) return _token;
            using var response = await httpClientFactory.CreateClient(nameof(NoahInvitations)).PostAsync(noah.Issuer + "/connect/token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = noah.InviteClientId,
                    ["client_secret"] = noah.InviteClientSecret,
                    ["scope"] = "IdentityServerApi",
                }), cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"The identity server refused the invitation client ({(int)response.StatusCode}).");
            var body = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken)
                       ?? throw new InvalidOperationException("Empty token response.");
            _token = body.AccessToken;
            _tokenExpires = DateTimeOffset.UtcNow.AddSeconds(Math.Max(0, body.ExpiresIn - 60));
            return _token;
        }
        finally
        {
            Lock.Release();
        }
    }

    private sealed record InviteRequest(
        [property: JsonPropertyName("email")] string Email,
        [property: JsonPropertyName("firstName")] string FirstName,
        [property: JsonPropertyName("lastName")] string LastName,
        [property: JsonPropertyName("tenantId")] string TenantId,
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("appUrl")] string AppUrl);

    private sealed class InviteResponse
    {
        [JsonPropertyName("success")] public bool Success { get; set; }
        [JsonPropertyName("message")] public string? Message { get; set; }
        [JsonPropertyName("invitationSent")] public bool InvitationSent { get; set; }
        [JsonPropertyName("errors")] public List<string>? Errors { get; set; }
    }

    private sealed class TokenResponse
    {
        [JsonPropertyName("access_token")] public string AccessToken { get; set; } = "";
        [JsonPropertyName("expires_in")] public int ExpiresIn { get; set; }
    }
}
