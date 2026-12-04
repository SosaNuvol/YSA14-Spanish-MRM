using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>The Leader role: everything an Admin has except callings (board, calling changes, catalog changes) and access.</summary>
public class LeaderTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    [DbFact]
    public async Task Leader_HasEverythingExceptCallings()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        var admin = api.ClientFor(api.AdminEmail);
        await Payload(await super.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Leader", role = "Leader", active = true }));
        var leader = api.ClientFor(api.ManagedEmail);

        Assert.Equal("Leader", (string?)(await Payload(await leader.GetAsync("/api/me")))["role"]);

        // Admin boards: read and write.
        foreach (var path in new[] { "/api/agendas", "/api/missionaries", "/api/converts", "/api/talks", "/api/members" })
            Assert.Equal(HttpStatusCode.OK, (await leader.GetAsync(path)).StatusCode);
        var member = api.NewProxy(ProxyIds.Member);
        (await leader.PutAsJsonAsync($"/api/members/{member}", new { given = "Lider", surname = "Prueba" })).EnsureSuccessStatusCode();

        // Callings: only the current ones (directory view), never a proposed calling, and no changes.
        var proposed = api.NewProxy(ProxyIds.Calling);
        (await admin.PutAsJsonAsync($"/api/callings/{proposed}", new { memberId = member, position = "Secretario", org = "clerks", stage = "proposed" })).EnsureSuccessStatusCode();
        var callings = (await Payload(await leader.GetAsync("/api/callings"))).AsArray();
        Assert.DoesNotContain(callings, x => (string?)x!["id"] == proposed);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await leader.PutAsJsonAsync($"/api/callings/{proposed}", new { memberId = member, position = "Secretario", org = "clerks", stage = "extended" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.DeleteAsync($"/api/callings/{proposed}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await leader.PutAsJsonAsync($"/api/catalog/{api.NewNodeCode("tlead")}", new { type = "group", nameEs = "Prueba", nameEn = "Test" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await leader.GetAsync("/api/catalog")).StatusCode);

        // Access stays with the bishopric.
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.GetAsync("/api/app-users")).StatusCode);
    }
}
