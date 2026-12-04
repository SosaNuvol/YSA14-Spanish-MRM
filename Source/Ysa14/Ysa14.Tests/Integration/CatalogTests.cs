using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>The calling catalog tree and callings placed by it. Fake people and test nodes only.</summary>
public class CatalogTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private async Task<JsonArray> Catalog(HttpClient c) => (await Payload(await c.GetAsync("/api/catalog"))).AsArray();

    private static JsonNode? Node(JsonArray all, string code) => all.FirstOrDefault(n => (string?)n!["code"] == code);

    private async Task Put(HttpClient admin, string code, object body) =>
        Assert.True((await admin.PutAsJsonAsync($"/api/catalog/{code}", body)).IsSuccessStatusCode, $"PUT {code}");

    [DbFact]
    public async Task Seeded_Tree_HasTwoQuorumsAndTwoSocieties_WithVariableDepth()
    {
        var all = await Catalog(api.ClientFor(api.MemberEmail));
        foreach (var org in new[] { "bishopric", "eq1", "eq2", "rs1", "rs2" })
        {
            var n = Node(all, org)!;
            Assert.Equal("group", (string?)n["type"]);
            Assert.Null((string?)n["parent"]);
        }
        // Organization > Calling
        Assert.Equal("bishopric", (string?)Node(all, "bishop")!["parent"]);
        // Organization > Group > Calling
        Assert.Equal("rs2_presidency", (string?)Node(all, "rs2_secretary")!["parent"]);
        Assert.Equal("rs2", (string?)Node(all, "rs2_presidency")!["parent"]);
        Assert.Equal(2, (int)Node(all, "rs1_activity")!["seats"]!);
        Assert.Equal("calling", (string?)Node(all, "eq2_fhe")!["type"]);
    }

    [DbFact]
    public async Task Admin_BuildsDeeperTree_Moves_Deactivates_AndMembersCannotEdit()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var member = api.ClientFor(api.MemberEmail);
        string org = api.NewNodeCode("torg"), g1 = api.NewNodeCode("tg1"), g2 = api.NewNodeCode("tg2"), call = api.NewNodeCode("tcall");

        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync($"/api/catalog/{org}",
            new { type = "group", nameEs = "Prueba", nameEn = "Test" })).StatusCode);

        await Put(admin, org, new { type = "group", nameEs = "Org de prueba", nameEn = "Test org" });
        await Put(admin, g1, new { parent = org, type = "group", nameEs = "Grupo 1", nameEn = "Group 1" });
        await Put(admin, g2, new { parent = g1, type = "group", nameEs = "Grupo 2", nameEn = "Group 2" });
        await Put(admin, call, new { parent = g2, type = "calling", nameEs = "Llamamiento", nameEn = "Calling", seats = 3 });

        var all = await Catalog(admin);
        Assert.Equal(g2, (string?)Node(all, call)!["parent"]);
        Assert.Equal(3, (int)Node(all, call)!["seats"]!);

        // Invalid: a calling under a calling, a calling at the top, a group inside itself, changing the type, bad code.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/catalog/{api.NewNodeCode("tbad")}",
            new { parent = call, type = "calling", nameEs = "x", nameEn = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/catalog/{api.NewNodeCode("tbad")}",
            new { type = "calling", nameEs = "x", nameEn = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/catalog/{g1}",
            new { parent = g2, nameEs = "Grupo 1", nameEn = "Group 1" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/catalog/{g1}",
            new { parent = org, type = "calling", nameEs = "Grupo 1", nameEn = "Group 1" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/catalog/Bad-Code",
            new { type = "group", nameEs = "x", nameEn = "x" })).StatusCode);

        // Move the calling up one level and rename it.
        await Put(admin, call, new { parent = g1, nameEs = "Llamamiento movido", nameEn = "Moved calling", seats = 3 });
        all = await Catalog(admin);
        Assert.Equal(g1, (string?)Node(all, call)!["parent"]);
        Assert.Equal("Moved calling", (string?)Node(all, call)!["nameEn"]);

        // Deactivating the organization hides everything under it from members; admins still see it.
        Assert.NotNull(Node(await Catalog(member), call));
        await Put(admin, org, new { nameEs = "Org de prueba", nameEn = "Test org", active = false });
        Assert.Null(Node(await Catalog(member), call));
        Assert.Null(Node(await Catalog(member), org));
        Assert.False((bool)Node(await Catalog(admin), org)!["active"]!);
    }

    [DbFact]
    public async Task Calling_PlacedByNode_ShowsInDirectory_AndLegacyStillSaves()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var who = api.NewProxy(ProxyIds.Member);
        (await admin.PutAsJsonAsync($"/api/members/{who}", new { given = "Nodo", surname = "Prueba Catalogo" })).EnsureSuccessStatusCode();

        var calling = api.NewProxy(ProxyIds.Calling);
        (await admin.PutAsJsonAsync($"/api/callings/{calling}", new
        {
            memberId = who, nodeCode = "rs2_secretary", kind = "call", stage = "setapart", done = true, since = "2026-12-01",
        })).EnsureSuccessStatusCode();

        var row = (await Payload(await admin.GetAsync("/api/callings"))).AsArray().Single(x => (string?)x!["id"] == calling)!;
        Assert.Equal("rs2_secretary", (string?)row["nodeCode"]);
        Assert.Equal("Secretaria de la Sociedad de Socorro", (string?)row["position"]);
        Assert.Null((string?)row["org"]);

        var dir = (await Payload(await api.ClientFor(api.MemberEmail).GetAsync("/api/callings"))).AsArray();
        Assert.Equal("rs2_secretary", (string?)dir.Single(x => (string?)x!["id"] == calling)!["nodeCode"]);

        // A group is not a calling; an unknown code is rejected.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/callings/{api.NewProxy(ProxyIds.Calling)}",
            new { memberId = who, nodeCode = "rs2_presidency" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/callings/{api.NewProxy(ProxyIds.Calling)}",
            new { memberId = who, nodeCode = "no_such_calling" })).StatusCode);

        // A calling from before the catalog (organization + text, no node) still saves, e.g. moving its stage.
        var legacy = api.NewProxy(ProxyIds.Calling);
        (await admin.PutAsJsonAsync($"/api/callings/{legacy}", new
        {
            memberId = who, position = "Consejero", org = "eq", kind = "call", stage = "proposed",
        })).EnsureSuccessStatusCode();
        var l = (await Payload(await admin.GetAsync("/api/callings"))).AsArray().Single(x => (string?)x!["id"] == legacy)!;
        Assert.Null((string?)l["nodeCode"]);
        Assert.Equal("eq", (string?)l["org"]);

        // Fixing it: pick the catalog calling.
        (await admin.PutAsJsonAsync($"/api/callings/{legacy}", new
        {
            memberId = who, nodeCode = "eq1_counselor1", kind = "call", stage = "approved",
        })).EnsureSuccessStatusCode();
        l = (await Payload(await admin.GetAsync("/api/callings"))).AsArray().Single(x => (string?)x!["id"] == legacy)!;
        Assert.Equal("eq1_counselor1", (string?)l["nodeCode"]);
        Assert.Null((string?)l["org"]);
    }
}
