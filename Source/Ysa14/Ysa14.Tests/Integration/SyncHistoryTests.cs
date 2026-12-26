using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>The sync history: SuperAdmin and Admin record and read runs; nobody else. Fake data only.</summary>
public class SyncHistoryTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private static object Run(params object[] changes) => new { source = "lcr-callings", notes = "test", changes };

    [DbFact]
    public async Task Admins_RecordAndRead_ARun()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var id = api.NewProxy(ProxyIds.SyncRun);
        (await admin.PutAsJsonAsync($"/api/sync-runs/{id}", Run(
            new { entity = "calling", action = "added", target = "YSCA:P001:00000000-0000-0000-0000-000000000001", label = "Test Person · Bishopric › Ward Clerk", details = "since 2026-08-23" },
            new { entity = "calling", action = "released", label = "Other Person · Music › Pianist" },
            new { entity = "catalog", action = "updated", target = "pianist", label = "Music › Pianist", details = "seats: 1 → 2" }))).EnsureSuccessStatusCode();

        var list = (await Payload(await api.ClientFor(api.SuperAdminEmail).GetAsync("/api/sync-runs"))).AsArray();
        var run = list.Single(x => (string?)x!["id"] == id)!;
        Assert.Equal("lcr-callings", (string?)run["source"]);
        Assert.Equal(api.AdminEmail, (string?)run["by"]);
        Assert.Equal(3, (int)run["total"]!);
        Assert.Equal(1, (int)run["counts"]!["released"]!);
        Assert.Null(run["changes"]);

        var one = await Payload(await admin.GetAsync($"/api/sync-runs/{id}"));
        var changes = one["changes"]!.AsArray();
        Assert.Equal(3, changes.Count);
        Assert.Equal("added", (string?)changes[0]!["action"]);
        Assert.Equal("since 2026-08-23", (string?)changes[0]!["details"]);

        // A run is written once.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/sync-runs/{id}", Run(new { entity = "calling", action = "added", label = "x" }))).StatusCode);
    }

    [DbFact]
    public async Task MembersAndLeaders_CannotSeeIt()
    {
        var member = api.ClientFor(api.MemberEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/sync-runs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync($"/api/sync-runs/{api.NewProxy(ProxyIds.SyncRun)}",
            Run(new { entity = "calling", action = "added", label = "x" }))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/sync-runs")).StatusCode);
    }

    [DbFact]
    public async Task BadRuns_AreRefused()
    {
        var admin = api.ClientFor(api.AdminEmail);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/sync-runs/{api.NewProxy(ProxyIds.SyncRun)}", Run())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/sync-runs/{api.NewProxy(ProxyIds.SyncRun)}",
            new { source = "elsewhere", changes = new[] { new { entity = "calling", action = "added", label = "x" } } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/sync-runs/{api.NewProxy(ProxyIds.SyncRun)}",
            Run(new { entity = "calling", action = "erased", label = "x" }))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/sync-runs/not-a-proxy", Run(new { entity = "calling", action = "added", label = "x" }))).StatusCode);
    }
}
