using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>The talk tracker: admins only, round trips, and the speaker suggestions. Fake people only.</summary>
public class TalksTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private static string Day(DateTime d) => d.ToString("yyyy-MM-dd");

    private async Task<string> NewMember(HttpClient admin, string given)
    {
        var id = api.NewProxy(ProxyIds.Member);
        (await admin.PutAsJsonAsync($"/api/members/{id}", new { given, surname = "Prueba Discursos" })).EnsureSuccessStatusCode();
        return id;
    }

    private async Task<string> NewTalk(HttpClient admin, object body)
    {
        var id = api.NewProxy(ProxyIds.Talk);
        (await admin.PutAsJsonAsync($"/api/talks/{id}", body)).EnsureSuccessStatusCode();
        return id;
    }

    [DbFact]
    public async Task Members_CanNotSeeTalks()
    {
        var member = api.ClientFor(api.MemberEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/talks")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/talks/suggestions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync($"/api/talks/{api.NewProxy(ProxyIds.Talk)}",
            new { name = "Alguien", date = "2026-12-06" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/talks")).StatusCode);
    }

    [DbFact]
    public async Task Admin_RoundTrip_AndDelete()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var who = await NewMember(admin, "Orador");
        var talk = await NewTalk(admin, new { memberId = who, date = "2026-12-06", kind = "talk", topic = "La gratitud", status = "assigned", notes = "10 min" });
        var visitor = await NewTalk(admin, new { name = "Visitante del sumo consejo", date = "2026-12-06", kind = "talk", status = "given" });

        var list = (await Payload(await admin.GetAsync("/api/talks"))).AsArray();
        var t = list.Single(x => (string?)x!["id"] == talk)!;
        Assert.Equal(who, (string?)t["memberId"]);
        Assert.Equal("2026-12-06", (string?)t["date"]);
        Assert.Equal("La gratitud", (string?)t["topic"]);
        Assert.Equal("assigned", (string?)t["status"]);
        Assert.Contains(list, x => (string?)x!["id"] == visitor && (string?)x["name"] == "Visitante del sumo consejo");

        (await admin.PutAsJsonAsync($"/api/talks/{talk}", new { memberId = who, date = "2026-12-06", kind = "talk", topic = "La gratitud", status = "given" })).EnsureSuccessStatusCode();
        Assert.Equal("given", (string?)(await Payload(await admin.GetAsync("/api/talks"))).AsArray().Single(x => (string?)x!["id"] == talk)!["status"]);

        (await admin.DeleteAsync($"/api/talks/{talk}")).EnsureSuccessStatusCode();
        Assert.DoesNotContain((await Payload(await admin.GetAsync("/api/talks"))).AsArray(), x => (string?)x!["id"] == talk);
    }

    [DbFact]
    public async Task Validation()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var r = await admin.PutAsJsonAsync($"/api/talks/{api.NewProxy(ProxyIds.Talk)}", new { kind = "sermon", status = "maybe", date = "06/12/2026" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var errors = JsonNode.Parse(await r.Content.ReadAsStringAsync())!["validationErrors"]!.AsObject();
        foreach (var f in new[] { "kind", "status", "date", "name" }) Assert.True(errors.ContainsKey(f), f);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/talks/YSCA:P001:3f2a5c1e-0000-4000-8000-000000000000",
            new { name = "x", date = "2026-12-06" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/talks/suggestions?within=-1")).StatusCode);
    }

    [DbFact]
    public async Task Confirmed_NeedsFirstOrSecond_OnePerSundayAndPart()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var one = await NewMember(admin, "Confirmado Uno");
        var two = await NewMember(admin, "Confirmado Dos");
        // A far-away Sunday of its own, so earlier runs never hold its places.
        var start = new DateTime(2090, 1, 1);
        var sunday = Day(start.AddDays((7 - (int)start.DayOfWeek) % 7 + 7 * Random.Shared.Next(0, 2000)));

        // Confirming a talk needs first or second.
        var r = await admin.PutAsJsonAsync($"/api/talks/{api.NewProxy(ProxyIds.Talk)}", new { memberId = one, date = sunday, kind = "talk", status = "confirmed" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True(JsonNode.Parse(await r.Content.ReadAsStringAsync())!["validationErrors"]!.AsObject().ContainsKey("part"));
        // A talk can not take a prayer's part, nor a testimony a talk's.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/talks/{api.NewProxy(ProxyIds.Talk)}",
            new { memberId = one, date = sunday, kind = "talk", status = "confirmed", part = "opening" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/talks/{api.NewProxy(ProxyIds.Talk)}",
            new { memberId = one, date = sunday, kind = "testimony", part = "first" })).StatusCode);

        var first = await NewTalk(admin, new { memberId = one, date = sunday, kind = "talk", status = "confirmed", part = "first" });
        var row = (await Payload(await admin.GetAsync("/api/talks"))).AsArray().Single(x => (string?)x!["id"] == first)!;
        Assert.Equal("confirmed", (string?)row["status"]);
        Assert.Equal("first", (string?)row["part"]);

        // Someone else can not be confirmed for the same place, but can for the other one.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/talks/{api.NewProxy(ProxyIds.Talk)}",
            new { memberId = two, date = sunday, kind = "youth", status = "confirmed", part = "first" })).StatusCode);
        var second = await NewTalk(admin, new { memberId = two, date = sunday, kind = "youth", status = "confirmed", part = "second" });

        // Saving the same talk again keeps its place; once given, the place is free for a new confirmation.
        (await admin.PutAsJsonAsync($"/api/talks/{first}", new { memberId = one, date = sunday, kind = "talk", status = "confirmed", part = "first", notes = "Llamó" })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/talks/{first}", new { memberId = one, date = sunday, kind = "talk", status = "given", part = "first" })).EnsureSuccessStatusCode();
        var again = await NewTalk(admin, new { memberId = two, date = sunday, kind = "talk", status = "confirmed", part = "first" });

        // A confirmed talk counts as the next assigned one in the suggestions.
        var sugg = (await Payload(await admin.GetAsync("/api/talks/suggestions?within=0&limit=1000"))).AsArray();
        Assert.Equal(sunday, (string?)sugg.Single(x => (string?)x!["memberId"] == two)!["nextAssignedDate"]);

        foreach (var id in new[] { first, second, again }) (await admin.DeleteAsync($"/api/talks/{id}")).EnsureSuccessStatusCode();
    }

    [DbFact]
    public async Task Suggestions_NeverFirst_ThenOldest_AndFilter()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var never = await NewMember(admin, "Nunca");
        var longAgo = await NewMember(admin, "Hace Tiempo");
        var recent = await NewMember(admin, "Reciente");
        var prayerOnly = await NewMember(admin, "Solo Oracion");
        var upcoming = await NewMember(admin, "Proximo");

        var today = DateTime.Today;
        await NewTalk(admin, new { memberId = longAgo, date = Day(today.AddMonths(-20)), kind = "talk", status = "given" });
        await NewTalk(admin, new { memberId = recent, date = Day(today.AddMonths(-2)), kind = "youth", status = "given" });
        await NewTalk(admin, new { memberId = recent, date = Day(today.AddMonths(-5)), kind = "talk", status = "given" });
        await NewTalk(admin, new { memberId = recent, date = Day(today.AddMonths(-1)), kind = "talk", status = "declined" });
        await NewTalk(admin, new { memberId = prayerOnly, date = Day(today.AddMonths(-1)), kind = "prayer", status = "given" });
        await NewTalk(admin, new { memberId = upcoming, date = Day(today.AddDays(10)), kind = "talk", status = "assigned" });

        var all = (await Payload(await admin.GetAsync("/api/talks/suggestions"))).AsArray()
            .Where(x => new[] { never, longAgo, recent, prayerOnly, upcoming }.Contains((string?)x!["memberId"])).ToList();
        var order = all.Select(x => (string?)x!["memberId"]).ToList();

        // Never spoken (including prayer-only and not-yet-given) before anyone who spoke; older before more recent.
        Assert.True(order.IndexOf(never) < order.IndexOf(longAgo));
        Assert.True(order.IndexOf(prayerOnly) < order.IndexOf(longAgo));
        Assert.True(order.IndexOf(upcoming) < order.IndexOf(longAgo));
        Assert.True(order.IndexOf(longAgo) < order.IndexOf(recent));

        var r = all.Single(x => (string?)x!["memberId"] == recent)!;
        Assert.Equal(2, (int)r["talksLast12Months"]!);            // the declined one does not count
        Assert.Equal(Day(today.AddMonths(-2)), (string?)r["lastTalkDate"]);
        var p = all.Single(x => (string?)x!["memberId"] == prayerOnly)!;
        Assert.Null(p["lastTalkDate"]);                            // prayers are not talks
        Assert.Equal(Day(today.AddMonths(-1)), (string?)p["lastPrayerDate"]);
        Assert.Equal(Day(today.AddDays(10)), (string?)all.Single(x => (string?)x!["memberId"] == upcoming)!["nextAssignedDate"]);

        // within=6 leaves out who gave a talk in the last 6 months, and keeps the rest.
        var filtered = (await Payload(await admin.GetAsync("/api/talks/suggestions?within=6"))).AsArray().Select(x => (string?)x!["memberId"]).ToList();
        Assert.DoesNotContain(recent, filtered);
        Assert.Contains(longAgo, filtered);
        Assert.Contains(never, filtered);
    }
}
