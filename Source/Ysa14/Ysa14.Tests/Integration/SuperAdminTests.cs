using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>The SuperAdmin role: all Admin rights, plus managing YSA.AppUsers (nobody else may).</summary>
public class SuperAdminTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    [DbFact]
    public async Task SuperAdmin_HasAdminRights()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        Assert.Equal("SuperAdmin", (string?)(await Payload(await super.GetAsync("/api/me")))["role"]);
        Assert.Equal(HttpStatusCode.OK, (await super.GetAsync("/api/agendas")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await super.GetAsync("/api/missionaries")).StatusCode);
    }

    [DbFact]
    public async Task OnlySuperAdmin_ManagesAppUsers()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClientFor(api.AdminEmail).GetAsync("/api/app-users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClientFor(api.MemberEmail).GetAsync("/api/app-users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await api.ClientFor(api.AdminEmail).PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, role = "Admin" })).StatusCode);
    }

    [DbFact]
    public async Task SuperAdmin_PromotesAndDeactivates()
    {
        var super = api.ClientFor(api.SuperAdminEmail);

        // Before: a plain Member.
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClientFor(api.ManagedEmail).GetAsync("/api/agendas")).StatusCode);

        var saved = await Payload(await super.PutAsJsonAsync("/api/app-users",
            new { email = api.ManagedEmail.ToUpperInvariant(), displayName = "Test Managed", role = "Admin" }));
        Assert.Equal(api.ManagedEmail, (string?)saved["email"]);
        Assert.Equal("Admin", (string?)saved["role"]);
        Assert.Equal(HttpStatusCode.OK, (await api.ClientFor(api.ManagedEmail).GetAsync("/api/agendas")).StatusCode);

        var list = (await Payload(await super.GetAsync("/api/app-users"))).AsArray();
        Assert.Contains(list, u => (string?)u!["email"] == api.ManagedEmail);

        (await super.DeleteAsync($"/api/app-users/{Uri.EscapeDataString(api.ManagedEmail)}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClientFor(api.ManagedEmail).GetAsync("/api/agendas")).StatusCode);
    }

    [DbFact]
    public async Task SuperAdmin_CanNotLockThemselvesOut()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await super.PutAsJsonAsync("/api/app-users", new { email = api.SuperAdminEmail, role = "Admin" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await super.DeleteAsync($"/api/app-users/{Uri.EscapeDataString(api.SuperAdminEmail)}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await super.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, role = "Owner" })).StatusCode);
    }
}
