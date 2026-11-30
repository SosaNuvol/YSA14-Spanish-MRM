using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Ysa14.WebApi.Host.Authorization;

namespace Ysa14.Tests.Support;

/// <summary>Makes Cloudflare-Access-shaped tokens signed with a test RSA key.</summary>
public sealed class AccessTokens
{
    public const string TeamDomain = "https://ysa14-test.cloudflareaccess.com";
    public const string Audience = "test-aud-0123456789abcdef";

    public RsaSecurityKey Key { get; } = new(RSA.Create(2048)) { KeyId = "test-kid" };

    public AccessOptions Options => new() { TeamDomain = TeamDomain, Audience = Audience };

    public string Create(string email, string? audience = null, string? issuer = null, DateTime? expires = null,
        SecurityKey? signWith = null, string algorithm = SecurityAlgorithms.RsaSha256)
    {
        var now = DateTime.UtcNow;
        var exp = expires ?? now.AddMinutes(10);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer ?? TeamDomain,
            Audience = audience ?? Audience,
            IssuedAt = exp.AddMinutes(-20) < now ? exp.AddMinutes(-20) : now,
            NotBefore = exp.AddMinutes(-20) < now ? exp.AddMinutes(-20) : now,
            Expires = exp,
            Subject = new ClaimsIdentity([new Claim("email", email)]),
            SigningCredentials = new SigningCredentials(signWith ?? Key, algorithm),
        });
    }
}

/// <summary>Hands the test key to the handler instead of fetching Cloudflare's certs.</summary>
public sealed class TestKeyStore(AccessTokens tokens) : IAccessKeyStore
{
    public Task<IReadOnlyList<SecurityKey>> GetKeysAsync(bool refresh, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SecurityKey>>([tokens.Key]);
}
