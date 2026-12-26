using System.Net;
using System.Net.Http.Headers;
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

    [DbFact]
    public async Task MemberPhotos_OnlyBishopricAndSecretaries()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        var admin = api.ClientFor(api.AdminEmail);
        await Payload(await super.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Leader", role = "Leader", active = true }));
        var leader = api.ClientFor(api.ManagedEmail);
        var member = api.ClientFor(api.MemberEmail);
        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        ByteArrayContent Png()
        {
            var c = new ByteArrayContent(png);
            c.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            return c;
        }
        async Task<string> Upload(HttpClient who)
        {
            var id = (string)(await Payload(await who.PostAsync("/api/photos", Png())))["id"]!;
            api.Track(id);
            return id;
        }

        // /api/me tells the page who may change members' photos.
        Assert.True((bool?)(await Payload(await super.GetAsync("/api/me")))["memberPhotos"]);
        Assert.True((bool?)(await Payload(await admin.GetAsync("/api/me")))["memberPhotos"]);
        Assert.False((bool?)(await Payload(await leader.GetAsync("/api/me")))["memberPhotos"] ?? false);
        Assert.False((bool?)(await Payload(await member.GetAsync("/api/me")))["memberPhotos"] ?? false);

        // A member never uploads a photo, not even their own.
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsync("/api/photos", Png())).StatusCode);

        // A secretary (Admin) and the bishopric (SuperAdmin) put a photo on a member.
        var person = api.NewProxy(ProxyIds.Member);
        var bySecretary = await Upload(admin);
        (await admin.PutAsJsonAsync($"/api/members/{person}", new { given = "Foto", surname = "Prueba", photo = bySecretary })).EnsureSuccessStatusCode();
        var byBishopric = await Upload(super);
        (await super.PutAsJsonAsync($"/api/members/{person}", new { given = "Foto", surname = "Prueba", photo = byBishopric })).EnsureSuccessStatusCode();

        // A Leader may upload (event flyers) but not put it on a member, take the photo off or delete it.
        var byLeader = await Upload(leader);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await leader.PutAsJsonAsync($"/api/members/{person}", new { given = "Foto", surname = "Prueba", photo = byLeader })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await leader.PutAsJsonAsync($"/api/members/{person}", new { given = "Foto", surname = "Prueba" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.DeleteAsync($"/api/photos/{byBishopric}")).StatusCode);
        // The Leader still edits the member's other details, keeping the photo.
        (await leader.PutAsJsonAsync($"/api/members/{person}", new { given = "Foto", surname = "Cambiada", photo = byBishopric })).EnsureSuccessStatusCode();
        var row = (await Payload(await admin.GetAsync("/api/members"))).AsArray().Single(x => (string?)x!["id"] == person)!;
        Assert.Equal(byBishopric, (string?)row["photo"]);
        // A new member with a photo, from a Leader: refused too.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await leader.PutAsJsonAsync($"/api/members/{api.NewProxy(ProxyIds.Member)}", new { given = "Nuevo", surname = "Prueba", photo = byLeader })).StatusCode);
        // An unused upload (not on a member) a Leader can still delete, like a flyer.
        (await leader.DeleteAsync($"/api/photos/{byLeader}")).EnsureSuccessStatusCode();

        // A secretary takes it off.
        (await admin.DeleteAsync($"/api/photos/{byBishopric}")).EnsureSuccessStatusCode();
        row = (await Payload(await admin.GetAsync("/api/members"))).AsArray().Single(x => (string?)x!["id"] == person)!;
        Assert.Null(row["photo"]);
    }
}
