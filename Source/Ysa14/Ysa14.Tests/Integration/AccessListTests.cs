using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// Access:RequireListed on: only emails the bishopric (SuperAdmins) put on the access list may use the app. Anyone else
/// who signs in through Cloudflare Access gets role None, only GET /api/me answers them, and they show up as a request.
/// </summary>
public class AccessListTests(RequireListedApiFixture api) : IClassFixture<RequireListedApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private static JsonNode? Find(JsonArray list, string email) => list.FirstOrDefault(u => (string?)u!["email"] == email);

    [DbFact]
    public async Task Unlisted_GetsNone_AndAppearsAsRequest_UntilTheBishopricLetsThemIn()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        var person = api.ClientFor(api.ManagedEmail);

        // Not on the list: /api/me answers with role None; everything else is refused, the directory too.
        Assert.Equal("None", (string?)(await Payload(await person.GetAsync("/api/me")))["role"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/callings")).StatusCode);

        // Their sign-in left an inactive row: an access request the bishopric can see.
        var request = Find((await Payload(await super.GetAsync("/api/app-users"))).AsArray(), api.ManagedEmail);
        Assert.NotNull(request);
        Assert.False((bool?)request!["active"]);
        Assert.NotNull((long?)request["lastSignIn"]);

        // Let in as a Member: the directory opens, the bishopric boards stay closed.
        await Payload(await super.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Managed", role = "Member", active = true }));
        Assert.Equal("Member", (string?)(await Payload(await person.GetAsync("/api/me")))["role"]);
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync("/api/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/agendas")).StatusCode);

        // Removed: back to None.
        (await super.DeleteAsync($"/api/app-users/{Uri.EscapeDataString(api.ManagedEmail)}")).EnsureSuccessStatusCode();
        Assert.Equal("None", (string?)(await Payload(await person.GetAsync("/api/me")))["role"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await person.GetAsync("/api/members")).StatusCode);
    }

    [DbFact]
    public async Task Listed_AdminsKeepTheirRights()
    {
        Assert.Equal(HttpStatusCode.OK, (await api.ClientFor(api.AdminEmail).GetAsync("/api/agendas")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.ClientFor(api.SuperAdminEmail).GetAsync("/api/app-users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClientFor(api.AdminEmail).GetAsync("/api/app-users")).StatusCode);
    }

    [DbFact]
    public async Task Unlisted_CanNotManageAccess()
    {
        var stranger = api.ClientFor(api.MemberEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync("/api/app-users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await stranger.PutAsJsonAsync("/api/app-users", new { email = api.MemberEmail, role = "SuperAdmin" })).StatusCode);
    }

    [DbFact]
    public async Task SuperAdmin_CanNotDeactivateThemselvesThroughSave()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await super.PutAsJsonAsync("/api/app-users", new { email = api.SuperAdminEmail, role = "SuperAdmin", active = false })).StatusCode);
    }
}
