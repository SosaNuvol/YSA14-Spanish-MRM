using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Ysa14.Tests.Support;
using Ysa14.WebApi.Host.Authorization;
using Xunit;

namespace Ysa14.Tests.Unit;

/// <summary>The same token checks the API uses (CloudflareAccessHandler.Parameters).</summary>
public class AccessTokenTests
{
    private readonly AccessTokens _tokens = new();

    private async Task<bool> IsValid(string token) =>
        (await new JsonWebTokenHandler().ValidateTokenAsync(token,
            CloudflareAccessHandler.Parameters(_tokens.Options, [_tokens.Key]))).IsValid;

    [Fact]
    public async Task GoodToken_IsAccepted() => Assert.True(await IsValid(_tokens.Create("someone@example.com")));

    [Fact]
    public async Task WrongAudience_IsRejected() =>
        Assert.False(await IsValid(_tokens.Create("someone@example.com", audience: "another-app")));

    [Fact]
    public async Task WrongIssuer_IsRejected() =>
        Assert.False(await IsValid(_tokens.Create("someone@example.com", issuer: "https://evil.cloudflareaccess.com")));

    [Fact]
    public async Task Expired_IsRejected() =>
        Assert.False(await IsValid(_tokens.Create("someone@example.com", expires: DateTime.UtcNow.AddMinutes(-5))));

    [Fact]
    public async Task OtherKey_IsRejected() =>
        Assert.False(await IsValid(_tokens.Create("someone@example.com", signWith: new RsaSecurityKey(RSA.Create(2048)) { KeyId = "test-kid" })));

    [Fact]
    public async Task SymmetricKey_IsRejected()
    {
        var hmac = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef"));
        Assert.False(await IsValid(_tokens.Create("someone@example.com", signWith: hmac, algorithm: SecurityAlgorithms.HmacSha256)));
    }

    [Fact]
    public async Task UnsignedToken_IsRejected()
    {
        var good = _tokens.Create("someone@example.com");
        var parts = good.Split('.');
        var header = Base64UrlEncoder.Encode("{\"alg\":\"none\",\"typ\":\"JWT\"}");
        Assert.False(await IsValid($"{header}.{parts[1]}."));
    }

    [Fact]
    public void Options_NotConfiguredUntilBothSet()
    {
        Assert.False(new AccessOptions().IsConfigured);
        Assert.False(new AccessOptions { TeamDomain = "https://REPLACE_WITH_TEAM.cloudflareaccess.com", Audience = "x" }.IsConfigured);
        Assert.True(_tokens.Options.IsConfigured);
    }
}
