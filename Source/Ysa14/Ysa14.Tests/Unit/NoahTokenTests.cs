using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Ysa14.WebApi.Host.Authorization;
using Xunit;

namespace Ysa14.Tests.Unit;

/// <summary>The same checks the API makes on a NOAH identity server token (NoahTokens).</summary>
public class NoahTokenTests
{
    private const string Authority = "https://identity-test.nuvol9.com";
    private const string Tenant = "YS14:31774:00000000-0000-0000-0000-000000000014";
    private static readonly NoahOptions Options = new() { Authority = Authority + "/", Audience = "ysa14-api", TenantId = Tenant };
    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "noah-kid" };

    private string Create(string? email = "someone@example.com", string? tenant = Tenant, object? verified = null,
        string audience = "ysa14-api", string issuer = Authority, DateTime? expires = null, SecurityKey? signWith = null)
    {
        var now = DateTime.UtcNow;
        var exp = expires ?? now.AddMinutes(10);
        var claims = new Dictionary<string, object> { ["email_verified"] = verified ?? true };
        if (email is not null) claims["email"] = email;
        if (tenant is not null) claims["tenant_id"] = tenant;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = exp.AddMinutes(-20) < now ? exp.AddMinutes(-20) : now,
            NotBefore = exp.AddMinutes(-20) < now ? exp.AddMinutes(-20) : now,
            Expires = exp,
            Subject = new ClaimsIdentity([new Claim("sub", Guid.NewGuid().ToString())]),
            Claims = claims,
            SigningCredentials = new SigningCredentials(signWith ?? _key, SecurityAlgorithms.RsaSha256),
        });
    }

    /// <summary>The email the API would sign in, or null.</summary>
    private async Task<string?> EmailOf(string token)
    {
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, NoahTokens.Parameters(Options, [_key]));
        return result.IsValid ? NoahTokens.Email(result.Claims, Options) : null;
    }

    [Fact]
    public async Task GoodToken_GivesTheEmail() => Assert.Equal("someone@example.com", await EmailOf(Create()));

    [Fact]
    public async Task VerifiedAsString_IsAccepted() => Assert.Equal("someone@example.com", await EmailOf(Create(verified: "true")));

    [Fact]
    public async Task OtherTenant_IsRejected() =>
        Assert.Null(await EmailOf(Create(tenant: "SOLA:3176D:198205F5-C1E1-4D80-8BFB-C7C6688BFDB6")));

    [Fact]
    public async Task NoTenant_IsRejected() => Assert.Null(await EmailOf(Create(tenant: null)));

    [Fact]
    public async Task UnverifiedEmail_IsRejected() => Assert.Null(await EmailOf(Create(verified: false)));

    [Fact]
    public async Task NoEmail_IsRejected() => Assert.Null(await EmailOf(Create(email: null)));

    [Fact]
    public async Task WrongAudience_IsRejected() => Assert.Null(await EmailOf(Create(audience: "solasta-api")));

    [Fact]
    public async Task WrongIssuer_IsRejected() => Assert.Null(await EmailOf(Create(issuer: "https://evil.example.com")));

    [Fact]
    public async Task Expired_IsRejected() => Assert.Null(await EmailOf(Create(expires: DateTime.UtcNow.AddMinutes(-5))));

    [Fact]
    public async Task OtherKey_IsRejected() =>
        Assert.Null(await EmailOf(Create(signWith: new RsaSecurityKey(RSA.Create(2048)) { KeyId = "noah-kid" })));

    [Fact]
    public void Options_NeedAuthorityAndTenant()
    {
        Assert.False(new NoahOptions().IsConfigured);
        Assert.False(new NoahOptions { Authority = Authority }.IsConfigured);
        Assert.True(Options.IsConfigured);
        Assert.False(Options.CanInvite);
        Assert.Equal(Authority, Options.Issuer);
    }

    [Theory]
    [InlineData("Ana María López", "ana@example.com", "Ana", "María López")]
    [InlineData("Bryan", "bryan@example.com", "Bryan", "")]
    [InlineData(null, "fiorella@example.com", "fiorella", "")]
    [InlineData("  ", "x@example.com", "x", "")]
    public void SplitName_FirstWordIsTheFirstName(string? name, string email, string first, string last) =>
        Assert.Equal((first, last), NoahInvitations.SplitName(name, email));
}
