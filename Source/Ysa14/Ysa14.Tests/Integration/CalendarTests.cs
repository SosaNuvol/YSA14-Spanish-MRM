using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// The ward calendar: leaders propose, only the bishopric (SuperAdmin) approves or declines, Members see approved
/// events only, recurring series and flyers. Dates are far in the future, so the tests never mix with real events.
/// </summary>
public class CalendarTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    // Within a year from now: the list only returns events from a year ago on, and these must stay listed.
    private static DateTime FarDay() => DateTime.Today.AddDays(200 + Random.Shared.Next(0, 100));

    private static string Day(DateTime d) => d.ToString("yyyy-MM-dd");

    private async Task<HttpClient> Leader()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        (await super.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Leader", role = "Leader", active = true }))
            .EnsureSuccessStatusCode();
        return api.ClientFor(api.ManagedEmail);
    }

    private static async Task<JsonArray> List(HttpClient c) => (await Payload(await c.GetAsync("/api/calendar"))).AsArray();

    private static async Task<JsonNode?> Find(HttpClient c, string id) => (await List(c)).SingleOrDefault(x => (string?)x!["id"] == id);

    [DbFact]
    public async Task Leader_Proposes_OnlyBishopricApproves_MembersSeeApprovedOnly()
    {
        var leader = await Leader();
        var super = api.ClientFor(api.SuperAdminEmail);
        var member = api.ClientFor(api.MemberEmail);
        var id = api.NewProxy(ProxyIds.CalendarEvent);
        var date = Day(FarDay());

        (await leader.PutAsJsonAsync($"/api/calendar/{id}", new
        {
            title = "Noche de juegos",
            description = "Juegos de mesa y pizza",
            organizer = "Actividades",
            location = "Centro de estaca",
            date,
            start = "19:00",
            end = "21:00",
        })).EnsureSuccessStatusCode();

        var e = (await Find(leader, id))!;
        Assert.Equal("proposed", (string?)e["status"]);
        Assert.Equal(api.ManagedEmail, (string?)e["proposedBy"]);
        Assert.Equal("19:00", (string?)e["start"]);
        Assert.Equal(date, (string?)e["date"]);

        // Members do not see it yet, and may not write.
        Assert.Null(await Find(member, id));
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync($"/api/calendar/{api.NewProxy(ProxyIds.CalendarEvent)}",
            new { title = "X", date })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/calendar")).StatusCode);

        // A leader may not approve.
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PutAsJsonAsync($"/api/calendar/{id}", new
        {
            title = "Noche de juegos", date, start = "19:00", end = "21:00", status = "approved",
        })).StatusCode);

        // The bishopric declines with a note, then approves.
        (await super.PutAsJsonAsync($"/api/calendar/{id}", new
        {
            title = "Noche de juegos", description = "Juegos de mesa y pizza", organizer = "Actividades",
            location = "Centro de estaca", date, start = "19:00", end = "21:00", status = "declined", decisionNote = "Cambien la hora",
        })).EnsureSuccessStatusCode();
        e = (await Find(leader, id))!;
        Assert.Equal("declined", (string?)e["status"]);
        Assert.Equal("Cambien la hora", (string?)e["decisionNote"]);
        Assert.Equal(api.SuperAdminEmail, (string?)e["decidedBy"]);
        Assert.Null(await Find(member, id));

        // The leader changes it: it goes back to the bishopric.
        (await leader.PutAsJsonAsync($"/api/calendar/{id}", new
        {
            title = "Noche de juegos", description = "Juegos de mesa y pizza", organizer = "Actividades",
            location = "Centro de estaca", date, start = "18:30", end = "20:30", status = "declined",
        })).EnsureSuccessStatusCode();
        e = (await Find(leader, id))!;
        Assert.Equal("proposed", (string?)e["status"]);
        Assert.Equal("Cambien la hora", (string?)e["decisionNote"]);

        (await super.PutAsJsonAsync($"/api/calendar/{id}", new
        {
            title = "Noche de juegos", description = "Juegos de mesa y pizza", organizer = "Actividades",
            location = "Centro de estaca", date, start = "18:30", end = "20:30", status = "approved",
        })).EnsureSuccessStatusCode();

        // Members see it now, without the bishopric's note or who decided.
        var m = (await Find(member, id))!;
        Assert.Equal("approved", (string?)m["status"]);
        Assert.Null(m["decisionNote"]);
        Assert.Null(m["proposedBy"]);
        Assert.Null(m["decidedBy"]);

        // An approved event is the bishopric's to delete.
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.DeleteAsync($"/api/calendar/{id}")).StatusCode);
        (await super.DeleteAsync($"/api/calendar/{id}")).EnsureSuccessStatusCode();
        Assert.Null(await Find(leader, id));
    }

    [DbFact]
    public async Task Leader_SavingWithoutChanges_KeepsTheApproval()
    {
        var leader = await Leader();
        var super = api.ClientFor(api.SuperAdminEmail);
        var id = api.NewProxy(ProxyIds.CalendarEvent);
        var date = Day(FarDay());
        var ev = new { title = "Devocional", date, status = "approved" };
        (await super.PutAsJsonAsync($"/api/calendar/{id}", ev)).EnsureSuccessStatusCode();
        (await leader.PutAsJsonAsync($"/api/calendar/{id}", ev)).EnsureSuccessStatusCode();
        Assert.Equal("approved", (string?)(await Find(leader, id))!["status"]);
    }

    [DbFact]
    public async Task WeeklySeries_EachOccurrenceOwnActivity_ApproveTheRest()
    {
        var leader = await Leader();
        var super = api.ClientFor(api.SuperAdminEmail);
        var member = api.ClientFor(api.MemberEmail);
        var first = FarDay();
        while (first.DayOfWeek != DayOfWeek.Monday) first = first.AddDays(1);
        var id = api.NewProxy(ProxyIds.CalendarEvent);

        (await leader.PutAsJsonAsync($"/api/calendar/{id}", new
        {
            title = "Noche de hogar",
            description = "Lección",
            date = Day(first),
            start = "19:00",
            repeat = new { every = "weekly", until = Day(first.AddDays(28)) },
        })).EnsureSuccessStatusCode();

        var all = await List(leader);
        var series = (string?)all.Single(x => (string?)x!["id"] == id)!["series"];
        Assert.NotNull(series);
        var occ = all.Where(x => (string?)x!["series"] == series).OrderBy(x => (string?)x!["date"]).ToList();
        Assert.Equal(5, occ.Count);
        Assert.All(occ, o => Assert.Equal("proposed", (string?)o!["status"]));
        Assert.All(occ, o => Assert.Equal("weekly", (string?)o!["recurrence"]));
        Assert.Equal(Day(first.AddDays(7)), (string?)occ[1]!["date"]);

        // The second Monday gets its own activity; the bishopric declines the third one by itself.
        var second = (string)occ[1]!["id"]!;
        (await leader.PutAsJsonAsync($"/api/calendar/{second}", new
        {
            title = "Noche de hogar", description = "Servicio en el templo", date = Day(first.AddDays(7)), start = "19:00",
        })).EnsureSuccessStatusCode();
        var third = (string)occ[2]!["id"]!;
        (await super.PutAsJsonAsync($"/api/calendar/{third}", new
        {
            title = "Noche de hogar", description = "Lección", date = Day(first.AddDays(14)), start = "19:00", status = "declined",
        })).EnsureSuccessStatusCode();

        // A leader can not decide a series.
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PostAsJsonAsync($"/api/calendar/series/{series}/decision",
            new { status = "approved" })).StatusCode);

        // Approve all that are still proposed: the declined one stays declined.
        var n = await Payload(await super.PostAsJsonAsync($"/api/calendar/series/{series}/decision", new { status = "approved" }));
        Assert.Equal(4, (int)n);
        all = await List(leader);
        Assert.Equal("Servicio en el templo", (string?)all.Single(x => (string?)x!["id"] == second)!["description"]);
        Assert.Equal("declined", (string?)all.Single(x => (string?)x!["id"] == third)!["status"]);
        Assert.Equal(4, (await List(member)).Count(x => (string?)x!["series"] == series));

        // Changing the time for the rest of the series sends the leader's changed ones back to the bishopric.
        (await leader.PutAsJsonAsync($"/api/calendar/{second}", new
        {
            title = "Noche de hogar", description = "Servicio en el templo", date = Day(first.AddDays(7)), start = "19:30", applyToSeries = true,
        })).EnsureSuccessStatusCode();
        all = await List(leader);
        var after = all.Where(x => (string?)x!["series"] == series).OrderBy(x => (string?)x!["date"]).ToList();
        Assert.Equal("19:00", (string?)after[0]!["start"]);
        Assert.Equal("approved", (string?)after[0]!["status"]);
        Assert.All(after.Skip(1), o => Assert.Equal("19:30", (string?)o!["start"]));
        Assert.All(after.Skip(1), o => Assert.Equal("proposed", (string?)o!["status"]));
        Assert.Equal("Lección", (string?)after[3]!["description"]);

        // Leaders can not delete approved dates; the bishopric deletes from the third date on.
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.DeleteAsync($"/api/calendar/series/{series}")).StatusCode);
        var gone = await Payload(await super.DeleteAsync($"/api/calendar/series/{series}?from={Day(first.AddDays(14))}"));
        Assert.Equal(3, (int)gone);
        Assert.Equal(2, (await List(leader)).Count(x => (string?)x!["series"] == series));
    }

    [DbFact]
    public async Task MonthlySeries_ThirdSaturday()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        var month = FarDay();
        var third = new DateTime(month.Year, month.Month, 1);
        while (third.DayOfWeek != DayOfWeek.Saturday) third = third.AddDays(1);
        third = third.AddDays(14);
        var id = api.NewProxy(ProxyIds.CalendarEvent);

        (await super.PutAsJsonAsync($"/api/calendar/{id}", new
        {
            title = "Viaje al templo",
            date = Day(third),
            start = "08:00",
            status = "approved",
            repeat = new { every = "monthly", week = 3, until = Day(third.AddMonths(3).AddDays(10)) },
        })).EnsureSuccessStatusCode();

        var all = await List(super);
        var series = (string?)all.Single(x => (string?)x!["id"] == id)!["series"];
        var dates = all.Where(x => (string?)x!["series"] == series).Select(x => DateTime.Parse((string)x!["date"]!)).OrderBy(d => d).ToList();
        Assert.Equal(4, dates.Count);
        Assert.All(dates, d => Assert.Equal(DayOfWeek.Saturday, d.DayOfWeek));
        Assert.All(dates, d => Assert.Equal(3, (d.Day - 1) / 7 + 1));
        Assert.All(all.Where(x => (string?)x!["series"] == series), o => Assert.Equal("approved", (string?)o!["status"]));
    }

    [DbFact]
    public async Task Flyer_MemberSeesItOnlyOnceApproved()
    {
        var leader = await Leader();
        var super = api.ClientFor(api.SuperAdminEmail);
        var member = api.ClientFor(api.MemberEmail);
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        var content = new ByteArrayContent(png);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var flyer = (string)(await Payload(await leader.PostAsync("/api/photos", content)))["id"]!;
        api.Track(flyer);

        var id = api.NewProxy(ProxyIds.CalendarEvent);
        var date = Day(FarDay());
        (await leader.PutAsJsonAsync($"/api/calendar/{id}", new { title = "Baile", date, flyerId = flyer })).EnsureSuccessStatusCode();
        Assert.Equal(flyer, (string?)(await Find(leader, id))!["flyerId"]);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync($"/api/photos/{flyer}")).StatusCode);

        (await super.PutAsJsonAsync($"/api/calendar/{id}", new { title = "Baile", date, flyerId = flyer, status = "approved" }))
            .EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync($"/api/photos/{flyer}")).StatusCode);

        // Deleting the photo takes it off the event.
        (await leader.DeleteAsync($"/api/photos/{flyer}")).EnsureSuccessStatusCode();
        Assert.Null((string?)(await Find(leader, id))!["flyerId"]);
    }

    [DbFact]
    public async Task Validation()
    {
        var leader = await Leader();
        var date = FarDay();
        async Task Bad(object body) => Assert.Equal(HttpStatusCode.BadRequest,
            (await leader.PutAsJsonAsync($"/api/calendar/{api.NewProxy(ProxyIds.CalendarEvent)}", body)).StatusCode);

        await Bad(new { date = Day(date) });                                       // no title
        await Bad(new { title = "X" });                                            // no date
        await Bad(new { title = "X", date = Day(date), start = "25:00" });
        await Bad(new { title = "X", date = Day(date), end = "10:00" });          // end without start
        await Bad(new { title = "X", date = Day(date), start = "10:00", end = "09:00" });
        await Bad(new { title = "X", date = Day(date), repeat = new { every = "daily", until = Day(date.AddDays(7)) } });
        await Bad(new { title = "X", date = Day(date), repeat = new { every = "weekly", until = Day(date.AddDays(400)) } });
        await Bad(new { title = "X", date = Day(date), flyerId = "not-a-photo" });
        Assert.Equal(HttpStatusCode.BadRequest, (await leader.PutAsJsonAsync("/api/calendar/YSTK:P001:00000000-0000-0000-0000-000000000000",
            new { title = "X", date = Day(date) })).StatusCode);
    }
}
