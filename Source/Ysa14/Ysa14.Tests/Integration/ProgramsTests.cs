using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// The sacrament meeting program: who may see it, one per Sunday, and only the bishopric (SuperAdmin) approves.
/// Dates are random Sundays far in the future, so the tests never collide with real programs on Dev.
/// </summary>
public class ProgramsTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private static string FarSunday()
    {
        var d = new DateTime(2090, 1, 1).AddDays(Random.Shared.Next(0, 3650));
        while (d.DayOfWeek != DayOfWeek.Sunday) d = d.AddDays(1);
        return d.ToString("yyyy-MM-dd");
    }

    private async Task<HttpClient> Leader()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        (await super.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Leader", role = "Leader", active = true }))
            .EnsureSuccessStatusCode();
        return api.ClientFor(api.ManagedEmail);
    }

    [DbFact]
    public async Task Members_CanNotSeePrograms()
    {
        var member = api.ClientFor(api.MemberEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/programs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync($"/api/programs/{api.NewProxy(ProxyIds.SacramentProgram)}",
            new { date = FarSunday() })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/programs")).StatusCode);
    }

    [DbFact]
    public async Task Leader_RoundTrip_AndOnePerSunday()
    {
        var leader = await Leader();
        var sunday = FarSunday();
        var id = api.NewProxy(ProxyIds.SacramentProgram);
        (await leader.PutAsJsonAsync($"/api/programs/{id}", new
        {
            date = sunday,
            presiding = "Obispo Prueba",
            conducting = "Hermano Prueba",
            openingHymn = "#105 Jesús de Nazaret",
            openingPrayer = "Hermana Prueba",
            announcements = "Actividad el viernes\nAyuno el próximo domingo",
            sacramentHymn = "#108 Mansos, reverentes hoy",
            parts = new object[]
            {
                new { type = "talk", name = "Orador Uno", topic = "La fe" },
                new { type = "hymn", name = "#99 Acompáñame" },
                new { type = "talk", name = "Orador Dos" },
                new { type = "talk" },   // a placeholder row is kept
            },
            closingHymn = "#80 Secreta oración",
            status = "ready",
        })).EnsureSuccessStatusCode();

        var p = (await Payload(await leader.GetAsync("/api/programs"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Equal(sunday, (string?)p["date"]);
        Assert.Equal("ready", (string?)p["status"]);
        Assert.Equal("regular", (string?)p["type"]);
        Assert.Equal("#108 Mansos, reverentes hoy", (string?)p["sacramentHymn"]);
        var parts = p["parts"]!.AsArray();
        Assert.Equal(4, parts.Count);
        Assert.Null(parts[3]!["name"]);
        Assert.Equal("hymn", (string?)parts[1]!["type"]);
        Assert.Equal("La fe", (string?)parts[0]!["topic"]);

        // A second program for the same Sunday is refused, whoever asks.
        var dup = await api.ClientFor(api.SuperAdminEmail).PutAsJsonAsync($"/api/programs/{api.NewProxy(ProxyIds.SacramentProgram)}", new { date = sunday });
        Assert.Equal(HttpStatusCode.BadRequest, dup.StatusCode);
        Assert.True(JsonNode.Parse(await dup.Content.ReadAsStringAsync())!["validationErrors"]!.AsObject().ContainsKey("date"));

        // Deleting frees the date.
        (await leader.DeleteAsync($"/api/programs/{id}")).EnsureSuccessStatusCode();
        (await leader.PutAsJsonAsync($"/api/programs/{api.NewProxy(ProxyIds.SacramentProgram)}", new { date = sunday })).EnsureSuccessStatusCode();
    }

    [DbFact]
    public async Task OnlyTheBishopricApproves_AndApprovedIsLocked()
    {
        var leader = await Leader();
        var admin = api.ClientFor(api.AdminEmail);
        var super = api.ClientFor(api.SuperAdminEmail);
        var sunday = FarSunday();
        var id = api.NewProxy(ProxyIds.SacramentProgram);
        (await leader.PutAsJsonAsync($"/api/programs/{id}", new { date = sunday, conducting = "Hermano Prueba", status = "ready" })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PutAsJsonAsync($"/api/programs/{id}", new { date = sunday, status = "approved" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync($"/api/programs/{id}", new { date = sunday, status = "approved" })).StatusCode);

        (await super.PutAsJsonAsync($"/api/programs/{id}", new { date = sunday, conducting = "Hermano Prueba", status = "approved" })).EnsureSuccessStatusCode();
        var p = (await Payload(await leader.GetAsync("/api/programs"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Equal("approved", (string?)p["status"]);
        Assert.Equal(api.SuperAdminEmail, (string?)p["approvedBy"]);
        Assert.NotNull(p["approved"]);

        // Approved: leaders and clerks can read it but not change or delete it.
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PutAsJsonAsync($"/api/programs/{id}", new { date = sunday, conducting = "Otro", status = "approved" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PutAsJsonAsync($"/api/programs/{id}", new { date = sunday, status = "draft" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.DeleteAsync($"/api/programs/{id}")).StatusCode);

        // The bishopric can reopen it.
        (await super.PutAsJsonAsync($"/api/programs/{id}", new { date = sunday, conducting = "Hermano Prueba", status = "draft" })).EnsureSuccessStatusCode();
        p = (await Payload(await leader.GetAsync("/api/programs"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Null(p["approvedBy"]);
        (await leader.PutAsJsonAsync($"/api/programs/{id}", new { date = sunday, conducting = "Otro", status = "ready" })).EnsureSuccessStatusCode();
    }

    [DbFact]
    public async Task Validation()
    {
        var leader = await Leader();
        var monday = DateTime.ParseExact(FarSunday(), "yyyy-MM-dd", null).AddDays(1).ToString("yyyy-MM-dd");
        var r = await leader.PutAsJsonAsync($"/api/programs/{api.NewProxy(ProxyIds.SacramentProgram)}", new
        {
            date = monday,
            type = "picnic",
            status = "done",
            parts = new object[] { new { type = "sermon", name = "x" }, new { name = "y", memberId = "not-a-member" } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var errors = JsonNode.Parse(await r.Content.ReadAsStringAsync())!["validationErrors"]!.AsObject();
        foreach (var f in new[] { "date", "type", "status", "parts[0].type", "parts[1].memberId" }) Assert.True(errors.ContainsKey(f), f);

        Assert.Equal(HttpStatusCode.BadRequest, (await leader.PutAsJsonAsync($"/api/programs/{api.NewProxy(ProxyIds.SacramentProgram)}", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await leader.PutAsJsonAsync("/api/programs/YSTK:P001:3f2a5c1e-0000-4000-8000-000000000000",
            new { date = FarSunday() })).StatusCode);
    }
}
