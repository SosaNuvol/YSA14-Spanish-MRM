using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Ysa14.Business.Security;
using Ysa14.Business.Services;

namespace Ysa14.WebApi.Host.Authorization;

/// <summary>Settings for signing in through Cloudflare Access (section "Access").</summary>
public sealed class AccessOptions
{
    public const string Section = "Access";

    /// <summary>The Zero Trust team domain, e.g. https://nuvol9.cloudflareaccess.com. Not secret.</summary>
    public string TeamDomain { get; set; } = "";

    /// <summary>The Access application's Audience (AUD) tag. Set as an IIS app pool variable (Access__Audience).</summary>
    public string Audience { get; set; } = "";

    /// <summary>
    /// Local development only: sign in as this email without a token. Refused at startup outside the Development
    /// environment. Set it with dotnet user-secrets, never in appsettings.
    /// </summary>
    public string DevEmail { get; set; } = "";

    /// <summary>
    /// When true, only emails with an active YSA.AppUsers row may use the app; anyone else Access lets in gets the
    /// role None and only GET /api/me answers them. The bishopric (SuperAdmins) manage that list in the app's Access
    /// screen. When false (the default), anyone Access lets in is a Member and sees the ward directory.
    /// Set as an IIS app pool variable (Access__RequireListed=true).
    /// </summary>
    public bool RequireListed { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(TeamDomain) && !string.IsNullOrWhiteSpace(Audience)
        && !TeamDomain.Contains("REPLACE", StringComparison.OrdinalIgnoreCase);

    public string Issuer => TeamDomain.TrimEnd('/');
}

/// <summary>The signing keys Cloudflare Access publishes at {team}/cdn-cgi/access/certs, cached.</summary>
public interface IAccessKeyStore
{
    Task<IReadOnlyList<SecurityKey>> GetKeysAsync(bool refresh, CancellationToken cancellationToken);
}

/// <inheritdoc />
public sealed class AccessKeyStore(IHttpClientFactory httpClientFactory, IOptions<AccessOptions> options, ILogger<AccessKeyStore> logger)
    : IAccessKeyStore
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

            var url = options.Value.Issuer + "/cdn-cgi/access/certs";
            var json = await httpClientFactory.CreateClient(nameof(AccessKeyStore)).GetStringAsync(url, cancellationToken);
            _keys = new JsonWebKeySet(json).GetSigningKeys().ToList();
            _fetched = DateTimeOffset.UtcNow;
            logger.LogInformation("Loaded {Count} Cloudflare Access signing keys.", _keys.Count);
            return _keys;
        }
        finally
        {
            _lock.Release();
        }
    }
}

/// <summary>
/// Authenticates each request by email, from one of two tokens:
/// <list type="bullet">
/// <item>A NOAH identity server access token in "Authorization: Bearer" (the Worker's sign-in, see NoahOptions): RS256
/// by the identity server's keys, aud = Noah:Audience, the ward's tenant, a verified email.</item>
/// <item>Otherwise the Cloudflare Access token (header Cf-Access-Jwt-Assertion, or the CF_Authorization cookie): RS256
/// signature by the team's keys, audience = the application's AUD tag, issuer = the team domain, not expired.</item>
/// </list>
/// The verified email is then given its role from YSA.AppUsers.
/// </summary>
public sealed class CloudflareAccessHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> schemeOptions,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IOptions<AccessOptions> accessOptions,
    IAccessKeyStore keyStore,
    IOptions<NoahOptions> noahOptions,
    INoahKeyStore noahKeys,
    IAppUserService appUsers,
    IHostEnvironment environment)
    : AuthenticationHandler<AuthenticationSchemeOptions>(schemeOptions, loggerFactory, encoder)
{
    public const string SchemeName = "CloudflareAccess";
    public const string TokenHeader = "Cf-Access-Jwt-Assertion";
    public const string TokenCookie = "CF_Authorization";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var access = accessOptions.Value;
        string? email;

        if (!string.IsNullOrWhiteSpace(access.DevEmail) && environment.IsDevelopment())
        {
            email = access.DevEmail;
        }
        else if (BearerToken() is { } bearer && noahOptions.Value.IsConfigured)
        {
            email = await ValidateNoahAsync(bearer, noahOptions.Value, refreshKeys: false)
                    ?? await ValidateNoahAsync(bearer, noahOptions.Value, refreshKeys: true);
            if (email is null) return AuthenticateResult.Fail("Invalid NOAH identity token.");
        }
        else
        {
            var token = Request.Headers[TokenHeader].FirstOrDefault() ?? Request.Cookies[TokenCookie];
            if (string.IsNullOrEmpty(token)) return AuthenticateResult.NoResult();
            if (!access.IsConfigured) return AuthenticateResult.Fail("Cloudflare Access is not configured.");

            email = await ValidateAsync(token, access, refreshKeys: false)
                    ?? await ValidateAsync(token, access, refreshKeys: true);
            if (email is null) return AuthenticateResult.Fail("Invalid Cloudflare Access token.");
        }

        email = email.Trim().ToLowerInvariant();
        var role = await appUsers.GetAccessAsync(email, Context.RequestAborted);
        var roleName = access.RequireListed && !role.Listed ? Roles.None : role.Role;
        var claims = new List<Claim>
        {
            new(Ysa14Claims.Email, email),
            new(Ysa14Claims.Role, roleName),
        };
        if (role.UserKey is { } key) claims.Add(new Claim(Ysa14Claims.UserKey, key.ToString()));
        if (role.Notes && roleName == Roles.SuperAdmin) claims.Add(new Claim(Ysa14Claims.Notes, "1"));
        if (role.Host is { } host && Roles.AppointmentHostRoles.Contains(roleName)) claims.Add(new Claim(Ysa14Claims.Host, host));

        var identity = new ClaimsIdentity(claims, SchemeName, Ysa14Claims.Email, Ysa14Claims.Role);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    /// <summary>The verified email, or null when the token does not validate with the current keys.</summary>
    private async Task<string?> ValidateAsync(string token, AccessOptions access, bool refreshKeys)
    {
        IReadOnlyList<SecurityKey> keys;
        try
        {
            keys = await keyStore.GetKeysAsync(refreshKeys, Context.RequestAborted);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Could not load the Cloudflare Access signing keys.");
            return null;
        }

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, Parameters(access, keys));
        if (!result.IsValid)
        {
            if (refreshKeys) Logger.LogWarning(result.Exception, "Rejected a Cloudflare Access token.");
            return null;
        }
        return result.Claims.TryGetValue("email", out var e) ? e as string : null;
    }

    private string? BearerToken()
    {
        var header = Request.Headers.Authorization.FirstOrDefault();
        return header is not null && header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) && header.Length > 7
            ? header[7..].Trim()
            : null;
    }

    /// <summary>The verified email of a NOAH access token, or null (bad token, other tenant, unverified email).</summary>
    private async Task<string?> ValidateNoahAsync(string token, NoahOptions noah, bool refreshKeys)
    {
        IReadOnlyList<SecurityKey> keys;
        try
        {
            keys = await noahKeys.GetKeysAsync(refreshKeys, Context.RequestAborted);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Could not load the NOAH identity server signing keys.");
            return null;
        }

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, NoahTokens.Parameters(noah, keys));
        if (!result.IsValid)
        {
            if (refreshKeys) Logger.LogWarning(result.Exception, "Rejected a NOAH identity token.");
            return null;
        }
        var email = NoahTokens.Email(result.Claims, noah);
        if (email is null && refreshKeys) Logger.LogWarning("Rejected a NOAH identity token: other tenant, or no verified email.");
        return email;
    }

    /// <summary>The token checks. Public so the tests can use the exact same rules.</summary>
    public static TokenValidationParameters Parameters(AccessOptions access, IEnumerable<SecurityKey> keys) => new()
    {
        ValidIssuer = access.Issuer,
        ValidAudience = access.Audience,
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

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        await Response.WriteAsJsonAsync(new { error = "unauthorized" });
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        await Response.WriteAsJsonAsync(new { error = "forbidden" });
    }
}

/// <summary>The signed-in person, read from the request's claims.</summary>
public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public string Email => User?.FindFirst(Ysa14Claims.Email)?.Value ?? "";

    public string Role => User?.FindFirst(Ysa14Claims.Role)?.Value is { } r && r is Roles.Admin or Roles.SuperAdmin or Roles.Leader or Roles.None ? r : Roles.Member;

    public Guid? UserKey => Guid.TryParse(User?.FindFirst(Ysa14Claims.UserKey)?.Value, out var k) ? k : null;

    public bool IsAdmin => User?.Identity?.IsAuthenticated == true && Role is Roles.Admin or Roles.SuperAdmin or Roles.Leader;

    public bool CanManageCallings => User?.Identity?.IsAuthenticated == true && Role is Roles.Admin or Roles.SuperAdmin;

    public bool IsSuperAdmin => User?.Identity?.IsAuthenticated == true && Role == Roles.SuperAdmin;

    public bool CanEditPrograms => User?.Identity?.IsAuthenticated == true && Roles.ProgramEditors.Contains(Role);

    public bool CanManageAppointments => User?.Identity?.IsAuthenticated == true && Roles.AppointmentEditors.Contains(Role);

    public bool CanReadNotes => User?.Identity?.IsAuthenticated == true && Role == Roles.SuperAdmin
        && User?.FindFirst(Ysa14Claims.Notes)?.Value == "1";

    public string? AppointmentHost => User?.Identity?.IsAuthenticated == true && Roles.AppointmentHostRoles.Contains(Role)
        && User?.FindFirst(Ysa14Claims.Host)?.Value is { } h && AppointmentHosts.All.Contains(h) ? h : null;
}

/// <summary>Authorization policy names.</summary>
public static class Policies
{
    /// <summary>Anyone Cloudflare Access let in who is on the access list (the ward directory). Not role None.</summary>
    public const string SignedIn = "SignedIn";

    /// <summary>Anyone with a valid Access token, listed or not. Only GET /api/me uses it.</summary>
    public const string Authenticated = "Authenticated";

    /// <summary>Bishopric, clerks and leaders (YSA.AppUsers.Role = SuperAdmin, Admin or Leader).</summary>
    public const string Admin = "Admin";

    /// <summary>Changes to callings and the calling catalog (Role = SuperAdmin or Admin; not Leader).</summary>
    public const string CallingsAdmin = "CallingsAdmin";

    /// <summary>The sacrament meeting program (Role in <see cref="Roles.ProgramEditors"/>: SuperAdmin, Admin, Leader).</summary>
    public const string Programs = "Programs";

    /// <summary>The bishop's appointments (Role in <see cref="Roles.AppointmentEditors"/>: SuperAdmin, Admin).</summary>
    public const string Appointments = "Appointments";

    /// <summary>Manages YSA.AppUsers (YSA.AppUsers.Role = SuperAdmin).</summary>
    public const string SuperAdmin = "SuperAdmin";
}
