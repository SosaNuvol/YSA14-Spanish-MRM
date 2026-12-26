using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// Members keep their phone, email or address private: then only the bishopric (SuperAdmin) and the clerks and
/// secretaries (Admin) see them. Not other Members (the ward directory), and not Leaders.
/// </summary>
public class PrivacyTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private static JsonNode Row(JsonNode list, string id) => list.AsArray().Single(x => (string?)x!["id"] == id)!;

    [DbFact]
    public async Task PrivateContact_OnlyBishopricAndSecretaries()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        var admin = api.ClientFor(api.AdminEmail);
        await Payload(await super.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Leader", role = "Leader", active = true }));
        var leader = api.ClientFor(api.ManagedEmail);
        var other = api.ClientFor($"ysa14-test-other-{Guid.NewGuid():N}@example.test");   // another member

        // The member's own record has the email they sign in with, and a calling, so they are in the directory.
        var me = api.NewProxy(ProxyIds.Member);
        (await admin.PutAsJsonAsync($"/api/members/{me}", new
        {
            given = "Privada", surname = "Prueba", phone = "(801) 555-0177", email = api.MemberEmail,
            address = new { street1 = "1 Privacy Ln", city = "Orem", state = "UT" },
        })).EnsureSuccessStatusCode();
        var calling = api.NewProxy(ProxyIds.Calling);
        (await admin.PutAsJsonAsync($"/api/callings/{calling}", new
        {
            memberId = me, position = "Pianista", org = "music", kind = "call", stage = "setapart", done = true, since = "2026-11-30",
        })).EnsureSuccessStatusCode();

        // Not private yet: the directory shows the phone and email.
        var row = Row(await Payload(await other.GetAsync("/api/members")), me);
        Assert.Equal("(801) 555-0177", (string?)row["phone"]);

        // The member makes all three private, from their own sign-in.
        var member = api.ClientFor(api.MemberEmail);
        var mine = await Payload(await member.GetAsync("/api/my-privacy"));
        Assert.True((bool?)mine["found"]);
        Assert.False((bool?)mine["phonePrivate"]);
        mine = await Payload(await member.PutAsJsonAsync("/api/my-privacy", new { phonePrivate = true, emailPrivate = true, addressPrivate = true }));
        Assert.True((bool?)mine["phonePrivate"]);

        // Another member: no phone or email in the directory.
        row = Row(await Payload(await other.GetAsync("/api/members")), me);
        Assert.Null(row["phone"]);
        Assert.Null(row["email"]);
        Assert.Null(row["address"]);

        // A Leader: the flags, not the values.
        row = Row(await Payload(await leader.GetAsync("/api/members")), me);
        Assert.Null(row["phone"]);
        Assert.Null(row["email"]);
        Assert.Null(row["address"]);
        Assert.True((bool?)row["phonePrivate"]);
        Assert.Equal(HttpStatusCode.OK, (await leader.GetAsync("/api/me")).StatusCode);
        Assert.False((bool?)(await Payload(await leader.GetAsync("/api/me")))["privateContact"] ?? false);

        // A Leader saving the member (without the hidden fields) keeps them, and can not lift the privacy.
        (await leader.PutAsJsonAsync($"/api/members/{me}", new { given = "Privada", surname = "Cambiada", phonePrivate = false })).EnsureSuccessStatusCode();

        // The secretaries and the bishopric still see everything.
        foreach (var staff in new[] { admin, super })
        {
            row = Row(await Payload(await staff.GetAsync("/api/members")), me);
            Assert.Equal("Cambiada", (string?)row["surname"]);
            Assert.Equal("(801) 555-0177", (string?)row["phone"]);
            Assert.Equal(api.MemberEmail, (string?)row["email"]);
            Assert.Equal("1 Privacy Ln", (string?)row["address"]!["street1"]);
            Assert.True((bool?)row["phonePrivate"]);
            Assert.True((bool?)row["addressPrivate"]);
        }
        Assert.True((bool?)(await Payload(await admin.GetAsync("/api/me")))["privateContact"]);

        // A secretary can lift one (the member asked them to).
        (await admin.PutAsJsonAsync($"/api/members/{me}", new
        {
            given = "Privada", surname = "Cambiada", phone = "(801) 555-0177", email = api.MemberEmail,
            address = new { street1 = "1 Privacy Ln", city = "Orem", state = "UT" }, phonePrivate = false,
        })).EnsureSuccessStatusCode();
        row = Row(await Payload(await other.GetAsync("/api/members")), me);
        Assert.Equal("(801) 555-0177", (string?)row["phone"]);
        Assert.Null(row["email"]);

        // Someone without a member record: nothing to set.
        Assert.False((bool?)(await Payload(await other.GetAsync("/api/my-privacy")))["found"]);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync("/api/my-privacy", new { phonePrivate = true })).StatusCode);
    }
}
