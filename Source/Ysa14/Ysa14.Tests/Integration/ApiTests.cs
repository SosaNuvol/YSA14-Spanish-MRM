using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>End-to-end checks of sign-in, role filtering and the data round trips, against Dev SOS_YSA14SP.</summary>
public class ApiTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Data(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private async Task<(string member, string calling)> SeedHolderAsync(HttpClient admin, string position = "Pianista")
    {
        var member = api.NewProxy(ProxyIds.Member);
        (await admin.PutAsJsonAsync($"/api/members/{member}", new
        {
            given = "Prueba", surname = "Directorio", pref = "Prue", gender = "F", age = 23,
            phone = "(801) 555-0199", email = "prueba@example.test", notes = "private note",
        })).EnsureSuccessStatusCode();
        var calling = api.NewProxy(ProxyIds.Calling);
        (await admin.PutAsJsonAsync($"/api/callings/{calling}", new
        {
            memberId = member, position, org = "music", kind = "call", stage = "setapart",
            done = true, since = "2026-11-30", notes = "calling note",
        })).EnsureSuccessStatusCode();
        return (member, calling);
    }

    [DbFact]
    public async Task NoToken_Is401_ButHealthIsOpen()
    {
        var anon = api.ClientFor(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/api/health")).StatusCode);
    }

    [DbFact]
    public async Task TokenForAnotherApp_Is401()
    {
        var client = api.ClientFor(null);
        client.DefaultRequestHeaders.Add("Cf-Access-Jwt-Assertion", api.Tokens.Create(api.AdminEmail, audience: "another-app"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/members")).StatusCode);
    }

    [DbFact]
    public async Task Me_ReportsRole()
    {
        var admin = await Data(await api.ClientFor(api.AdminEmail).GetAsync("/api/me"));
        Assert.Equal("Admin", (string?)admin["role"]);
        var member = await Data(await api.ClientFor(api.MemberEmail.ToUpperInvariant()).GetAsync("/api/me"));
        Assert.Equal("Member", (string?)member["role"]);
        Assert.Equal(api.MemberEmail, (string?)member["email"]);
    }

    [DbFact]
    public async Task Member_SeesOnlyTheDirectory()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var (holder, calling) = await SeedHolderAsync(admin);

        // Someone with no calling, and a proposed (not yet done) calling: neither may reach a Member.
        var hidden = api.NewProxy(ProxyIds.Member);
        (await admin.PutAsJsonAsync($"/api/members/{hidden}", new { given = "Oculto", surname = "Sinllamamiento" })).EnsureSuccessStatusCode();
        var proposed = api.NewProxy(ProxyIds.Calling);
        (await admin.PutAsJsonAsync($"/api/callings/{proposed}", new { memberId = hidden, position = "Secretario", org = "clerks", stage = "proposed" })).EnsureSuccessStatusCode();

        var member = api.ClientFor(api.MemberEmail);
        var members = (await Data(await member.GetAsync("/api/members"))).AsArray();
        var row = members.Single(m => (string?)m!["id"] == holder)!;
        Assert.Equal("Prueba", (string?)row["given"]);
        Assert.Equal("(801) 555-0199", (string?)row["phone"]);
        Assert.Null(row["notes"]);
        Assert.Null(row["age"]);
        Assert.Null(row["gender"]);
        Assert.DoesNotContain(members, m => (string?)m!["id"] == hidden);

        var callings = (await Data(await member.GetAsync("/api/callings"))).AsArray();
        var c = callings.Single(x => (string?)x!["id"] == calling)!;
        Assert.Equal("Pianista", (string?)c["position"]);
        Assert.Null(c["notes"]);
        Assert.DoesNotContain(callings, x => (string?)x!["id"] == proposed);

        foreach (var path in new[] { "/api/missionaries", "/api/converts", "/api/agendas" })
            Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.PutAsJsonAsync($"/api/members/{holder}", new { given = "X", surname = "Y" })).StatusCode);
    }

    [DbFact]
    public async Task Admin_SeesEverything()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var (holder, calling) = await SeedHolderAsync(admin, "Director de música");
        var m = (await Data(await admin.GetAsync("/api/members"))).AsArray().Single(x => (string?)x!["id"] == holder)!;
        Assert.Equal("private note", (string?)m["notes"]);
        Assert.Equal(23, (int?)m["age"]);
        var c = (await Data(await admin.GetAsync("/api/callings"))).AsArray().Single(x => (string?)x!["id"] == calling)!;
        Assert.Equal("calling note", (string?)c["notes"]);
        Assert.Equal("setapart", (string?)c["stage"]);
        Assert.Equal("Director de música", (string?)c["position"]);
    }

    [DbFact]
    public async Task BirthDateAndAddress_AdminsOnly()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var (holder, _) = await SeedHolderAsync(admin);
        (await admin.PutAsJsonAsync($"/api/members/{holder}", new
        {
            given = "Prueba", surname = "Directorio", phone = "(801) 555-0199", email = "prueba@example.test", age = 99,
            birthDate = "2004-02-29",
            address = new { street1 = "123 N Test St", street2 = "Apt 4", city = "Orem", state = "Utah", postalCode = "84057", country = "United States" },
        })).EnsureSuccessStatusCode();

        var m = (await Data(await admin.GetAsync("/api/members"))).AsArray().Single(x => (string?)x!["id"] == holder)!;
        Assert.Equal("2004-02-29", (string?)m["birthDate"]);
        Assert.Equal("Orem", (string?)m["address"]!["city"]);
        Assert.Equal("Apt 4", (string?)m["address"]!["street2"]);
        Assert.NotEqual(99, (int?)m["age"]); // the birth date drives the age

        // A Member never receives them, even for someone shown in the directory.
        var member = api.ClientFor(api.MemberEmail);
        var raw = await (await member.GetAsync("/api/members")).Content.ReadAsStringAsync();
        Assert.Contains(holder, raw);
        Assert.DoesNotContain("2004-02-29", raw);
        Assert.DoesNotContain("Test St", raw);
        Assert.DoesNotContain("84057", raw);
        var callings = await (await member.GetAsync("/api/callings")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Test St", callings);

        // Bad values are refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/members/{holder}",
            new { given = "P", surname = "D", birthDate = "2999-01-01" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/members/{holder}",
            new { given = "P", surname = "D", address = new { postalCode = new string('9', 21) } })).StatusCode);
    }

    [DbFact]
    public async Task Release_LinksToTheCallingItReleases()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var (holder, calling) = await SeedHolderAsync(admin);
        var release = api.NewProxy(ProxyIds.Calling);
        (await admin.PutAsJsonAsync($"/api/callings/{release}", new
        {
            memberId = holder, position = "Pianista", org = "music", kind = "release", stage = "proposed", linked = calling,
        })).EnsureSuccessStatusCode();
        var row = (await Data(await admin.GetAsync("/api/callings"))).AsArray().Single(x => (string?)x!["id"] == release)!;
        Assert.Equal(calling, (string?)row["linked"]);

        // A call can not link to another calling.
        var bad = api.NewProxy(ProxyIds.Calling);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/callings/{bad}", new
        {
            memberId = holder, position = "X", kind = "call", linked = calling,
        })).StatusCode);
    }

    [DbFact]
    public async Task Writes_NeedTheAppHeader()
    {
        var noHeader = api.ClientFor(api.AdminEmail, appHeader: false);
        var id = api.NewProxy(ProxyIds.Member);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await noHeader.PutAsJsonAsync($"/api/members/{id}", new { given = "A", surname = "B" })).StatusCode);
    }

    [DbFact]
    public async Task Validation_ReturnsFieldErrors()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var id = api.NewProxy(ProxyIds.Calling);
        var r = await admin.PutAsJsonAsync($"/api/callings/{id}", new { name = "Alguien", position = "", stage = "bogus", date = "30/11/2026" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var errors = JsonNode.Parse(await r.Content.ReadAsStringAsync())!["validationErrors"]!.AsObject();
        Assert.True(errors.ContainsKey("position"));
        Assert.True(errors.ContainsKey("stage"));
        Assert.True(errors.ContainsKey("date"));

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync("/api/callings/YSME:P001:3f2a5c1e-0000-4000-8000-000000000000", new { name = "x", position = "y" })).StatusCode);
    }

    [DbFact]
    public async Task Boards_RoundTrip_AndDelete()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var mis = api.NewProxy(ProxyIds.MissionaryCandidate);
        (await admin.PutAsJsonAsync($"/api/missionaries/{mis}", new { name = "Futuro Misionero", stage = "papers", mission = "Mexico Puebla", extender = "Hno. Ruiz", date = "2027-03-01" })).EnsureSuccessStatusCode();
        var conv = api.NewProxy(ProxyIds.NewConvert);
        (await admin.PutAsJsonAsync($"/api/converts/{conv}", new { name = "Nuevo Converso", stage = "confirmed", date = "2026-10-04", extender = "Hnos. Pérez" })).EnsureSuccessStatusCode();

        var m = (await Data(await admin.GetAsync("/api/missionaries"))).AsArray().Single(x => (string?)x!["id"] == mis)!;
        Assert.Equal("papers", (string?)m["stage"]);
        Assert.Equal("2027-03-01", (string?)m["date"]);
        var c = (await Data(await admin.GetAsync("/api/converts"))).AsArray().Single(x => (string?)x!["id"] == conv)!;
        Assert.Equal("Hnos. Pérez", (string?)c["extender"]);

        (await admin.DeleteAsync($"/api/converts/{conv}")).EnsureSuccessStatusCode();
        Assert.DoesNotContain((await Data(await admin.GetAsync("/api/converts"))).AsArray(), x => (string?)x!["id"] == conv);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/converts/{conv}")).StatusCode);
    }

    [DbFact]
    public async Task Callings_NoReplyStage_RoundTrips()
    {
        // "Sin respuesta": people the bishopric can not reach, or who do not answer (20261227_1600_AlterYSA_CallingsNoReply).
        var admin = api.ClientFor(api.AdminEmail);
        var id = api.NewProxy(ProxyIds.Calling);
        (await admin.PutAsJsonAsync($"/api/callings/{id}", new { name = "Sin Contestar", position = "Secretario", org = "clerks", kind = "call", stage = "noreply" })).EnsureSuccessStatusCode();
        var c = (await Data(await admin.GetAsync("/api/callings"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Equal("noreply", (string?)c["stage"]);

        (await admin.PutAsJsonAsync($"/api/callings/{id}", new { name = "Sin Contestar", position = "Secretario", org = "clerks", kind = "call", stage = "approved" })).EnsureSuccessStatusCode();
        c = (await Data(await admin.GetAsync("/api/callings"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Equal("approved", (string?)c["stage"]);
        (await admin.DeleteAsync($"/api/callings/{id}")).EnsureSuccessStatusCode();
    }

    [DbFact]
    public async Task Callings_UnresponsiveFlag_AndHistory()
    {
        // 20261227_1700_AddYSA_CallingHistory: the flag stays in its column; each change is recorded with who made it.
        var admin = api.ClientFor(api.AdminEmail);
        var id = api.NewProxy(ProxyIds.Calling);
        object Doc(string stage, bool? flag) => new { name = "Sin Contestar", position = "Secretario", org = "clerks", kind = "call", stage, unresponsive = flag };
        (await admin.PutAsJsonAsync($"/api/callings/{id}", Doc("approved", false))).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/callings/{id}", Doc("extended", true))).EnsureSuccessStatusCode();

        var c = (await Data(await admin.GetAsync("/api/callings"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.True((bool)c["unresponsive"]!);
        Assert.NotNull((string?)c["unresponsiveAt"]);

        // A page that sends no flag keeps it.
        (await admin.PutAsJsonAsync($"/api/callings/{id}", Doc("extended", null))).EnsureSuccessStatusCode();
        c = (await Data(await admin.GetAsync("/api/callings"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.True((bool)c["unresponsive"]!);

        var h = await Data(await admin.GetAsync($"/api/callings/{id}/history"));
        var events = h["events"]!.AsArray();
        Assert.Equal(new[] { "created", "stage", "flagged" }, events.Select(e => (string)e!["action"]!).ToArray());
        Assert.Equal("approved", (string?)events[1]!["from"]);
        Assert.Equal("extended", (string?)events[1]!["to"]);
        Assert.All(events, e => Assert.False(string.IsNullOrEmpty((string?)e!["by"])));

        // Members (and Leaders) do not see the callings board's history.
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClientFor(api.MemberEmail).GetAsync($"/api/callings/{id}/history")).StatusCode);
        (await admin.DeleteAsync($"/api/callings/{id}")).EnsureSuccessStatusCode();
    }

    [DbFact]
    public async Task Agenda_ChildrenFollowEachSave()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var id = api.NewProxy(ProxyIds.Agenda);
        object Doc(string[] items, (string t, string who, bool done)[] actions) => new
        {
            type = "council", date = "2026-12-07", presiding = "Obispo", attend = "Obispado, RS, EQ",
            items = items.Select(t => new { t, n = "notas de " + t }),
            actions = actions.Select(a => new { a.t, a.who, a.done }),
        };

        (await admin.PutAsJsonAsync($"/api/agendas/{id}", Doc(["Uno", "Dos", "Tres"], [("Visitar", "Hno. A", false)]))).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/agendas/{id}", Doc(["Uno", "Tres"], [("Visitar", "Hno. A", true), ("Llamar", "Hna. B", false)]))).EnsureSuccessStatusCode();

        var a = (await Data(await admin.GetAsync("/api/agendas"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Equal(new[] { "Uno", "Tres" }, a["items"]!.AsArray().Select(i => (string)i!["t"]!).ToArray());
        Assert.Equal("notas de Tres", (string?)a["items"]![1]!["n"]);
        var acts = a["actions"]!.AsArray();
        Assert.Equal(2, acts.Count);
        Assert.True((bool)acts[0]!["done"]!);
        Assert.Equal("Hna. B", (string?)acts[1]!["who"]);
        Assert.Equal("2026-12-07", (string?)a["date"]);
    }

    [DbFact]
    public async Task Photos_AdminUploads_MemberSeesOnlyDirectoryPhotos()
    {
        var admin = api.ClientFor(api.AdminEmail);
        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

        async Task<string> Upload()
        {
            var content = new ByteArrayContent(png);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            var id = (string)(await Data(await admin.PostAsync("/api/photos", content)))["id"]!;
            api.Track(id);
            return id;
        }

        var shown = await Upload();
        var unlinked = await Upload();

        var (holder, _) = await SeedHolderAsync(admin);
        (await admin.PutAsJsonAsync($"/api/members/{holder}", new { given = "Prueba", surname = "Directorio", photo = shown })).EnsureSuccessStatusCode();

        var member = api.ClientFor(api.MemberEmail);
        var r = await member.GetAsync($"/api/photos/{shown}");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("image/png", r.Content.Headers.ContentType?.MediaType);
        Assert.Equal(png, await r.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync($"/api/photos/{unlinked}")).StatusCode);

        // Not an image: refused.
        var html = new ByteArrayContent("<html>hi</html>"u8.ToArray());
        html.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync("/api/photos", html)).StatusCode);

        // Deleting unlinks it from the member.
        (await admin.DeleteAsync($"/api/photos/{shown}")).EnsureSuccessStatusCode();
        var m = (await Data(await admin.GetAsync("/api/members"))).AsArray().Single(x => (string?)x!["id"] == holder)!;
        Assert.Null(m["photo"]);
    }
}
