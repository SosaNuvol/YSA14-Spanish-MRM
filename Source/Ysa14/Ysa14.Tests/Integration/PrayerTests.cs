using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>The prayer tracker: opening/closing part, prayer stats apart from talks, prayer suggestions. Fake people only.</summary>
public class PrayerTests(ApiFixture api) : IClassFixture<ApiFixture>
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
        (await admin.PutAsJsonAsync($"/api/members/{id}", new { given, surname = "Prueba Oraciones" })).EnsureSuccessStatusCode();
        return id;
    }

    private async Task<string> NewTalk(HttpClient admin, object body)
    {
        var id = api.NewProxy(ProxyIds.Talk);
        (await admin.PutAsJsonAsync($"/api/talks/{id}", body)).EnsureSuccessStatusCode();
        return id;
    }

    [DbFact]
    public async Task Part_OnlyForPrayers()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var who = await NewMember(admin, "Parte");
        var opening = await NewTalk(admin, new { memberId = who, date = "2026-12-06", kind = "prayer", part = "opening", status = "assigned" });
        var row = (await Payload(await admin.GetAsync("/api/talks"))).AsArray().Single(x => (string?)x!["id"] == opening)!;
        Assert.Equal("opening", (string?)row["part"]);
        Assert.Equal("prayer", (string?)row["kind"]);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/talks/{api.NewProxy(ProxyIds.Talk)}",
            new { memberId = who, date = "2026-12-06", kind = "talk", part = "opening" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/talks/{api.NewProxy(ProxyIds.Talk)}",
            new { memberId = who, date = "2026-12-06", kind = "prayer", part = "middle" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/talks/suggestions?kind=sermon")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClientFor(api.MemberEmail).GetAsync("/api/talks/suggestions?kind=prayer")).StatusCode);
    }

    [DbFact]
    public async Task PrayerSuggestions_NeverFirst_ThenOldest_SeparateFromTalks()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var never = await NewMember(admin, "NuncaOro");
        var longAgo = await NewMember(admin, "OroHaceTiempo");
        var recent = await NewMember(admin, "OroReciente");
        var talkerOnly = await NewMember(admin, "SoloDiscurso");
        var next = await NewMember(admin, "OroProximo");
        var today = DateTime.Today;

        await NewTalk(admin, new { memberId = longAgo, date = Day(today.AddMonths(-18)), kind = "prayer", part = "closing", status = "given" });
        await NewTalk(admin, new { memberId = recent, date = Day(today.AddMonths(-1)), kind = "prayer", part = "opening", status = "given" });
        await NewTalk(admin, new { memberId = recent, date = Day(today.AddMonths(-4)), kind = "prayer", part = "closing", status = "given" });
        await NewTalk(admin, new { memberId = recent, date = Day(today.AddDays(-14)), kind = "prayer", part = "opening", status = "declined" });
        await NewTalk(admin, new { memberId = talkerOnly, date = Day(today.AddMonths(-1)), kind = "talk", status = "given" });
        await NewTalk(admin, new { memberId = next, date = Day(today.AddDays(7)), kind = "prayer", part = "opening", status = "assigned" });

        var mine = new[] { never, longAgo, recent, talkerOnly, next };
        var all = (await Payload(await admin.GetAsync("/api/talks/suggestions?kind=prayer"))).AsArray()
            .Where(x => mine.Contains((string?)x!["memberId"])).ToList();
        var order = all.Select(x => (string?)x!["memberId"]).ToList();

        // Never prayed (including someone who only gave a talk) before anyone who prayed; older before recent.
        Assert.True(order.IndexOf(never) < order.IndexOf(longAgo));
        Assert.True(order.IndexOf(talkerOnly) < order.IndexOf(longAgo));
        Assert.True(order.IndexOf(longAgo) < order.IndexOf(recent));

        var r = all.Single(x => (string?)x!["memberId"] == recent)!;
        Assert.Equal(2, (int)r["prayersLast12Months"]!);          // the declined one does not count
        Assert.Equal(Day(today.AddMonths(-1)), (string?)r["lastPrayerDate"]);
        Assert.Equal(0, (int)r["talksLast12Months"]!);            // prayers are not talks
        var n = all.Single(x => (string?)x!["memberId"] == next)!;
        Assert.Equal(Day(today.AddDays(7)), (string?)n["nextAssignedPrayerDate"]);
        Assert.Null(n["nextAssignedDate"]);                        // a prayer assignment is not a talk assignment

        // within=3 hides who prayed in the last 3 months, by prayers only.
        var filtered = (await Payload(await admin.GetAsync("/api/talks/suggestions?kind=prayer&within=3"))).AsArray()
            .Select(x => (string?)x!["memberId"]).ToList();
        Assert.DoesNotContain(recent, filtered);
        Assert.Contains(longAgo, filtered);
        Assert.Contains(talkerOnly, filtered);

        // The talk suggestions are unchanged by prayers: the recent prayer-giver has never given a talk.
        var talks = (await Payload(await admin.GetAsync("/api/talks/suggestions?within=3"))).AsArray()
            .Select(x => (string?)x!["memberId"]).ToList();
        Assert.Contains(recent, talks);
        Assert.DoesNotContain(talkerOnly, talks);
    }
}
