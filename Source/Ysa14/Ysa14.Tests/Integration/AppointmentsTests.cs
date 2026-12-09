using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// The bishop's appointments: only SuperAdmin and Admin, round trips, reasons kept like a catalog, day changes and
/// validation. Fake data only; day changes use dates in 2099 (deleted at the end).
/// </summary>
public class AppointmentsTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private static async Task<JsonObject> Errors(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        return JsonNode.Parse(await r.Content.ReadAsStringAsync())!["validationErrors"]!.AsObject();
    }

    private static string Soon(int days) => DateTime.Today.AddDays(days).ToString("yyyy-MM-dd");

    [DbFact]
    public async Task OnlyBishopricAndClerks()
    {
        var member = api.ClientFor(api.MemberEmail);
        foreach (var path in new[] { "/api/appointments", "/api/appointment-reasons", "/api/appointment-schedule" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await api.ClientFor(api.AdminEmail).GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await api.ClientFor(api.SuperAdminEmail).GetAsync(path)).StatusCode);
        }

        // Leaders see almost everything, but not who meets the bishop and why.
        var super = api.ClientFor(api.SuperAdminEmail);
        await Payload(await super.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Leader", role = "Leader", active = true }));
        var leader = api.ClientFor(api.ManagedEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.GetAsync("/api/appointments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PutAsJsonAsync($"/api/appointments/{api.NewProxy(ProxyIds.Appointment)}",
            new { name = "Visita", date = Soon(3), time = "19:30" })).StatusCode);
    }

    [DbFact]
    public async Task Admin_RoundTrip_WithReason()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var reasons = (await Payload(await admin.GetAsync("/api/appointment-reasons"))).AsArray();
        Assert.Contains(reasons, r => (string?)r!["code"] == "temple");

        var memberId = api.NewProxy(ProxyIds.Member);
        (await admin.PutAsJsonAsync($"/api/members/{memberId}", new { given = "Cita", surname = "Prueba" })).EnsureSuccessStatusCode();

        var id = api.NewProxy(ProxyIds.Appointment);
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { memberId, date = Soon(5), time = "11:15", reason = "temple", notes = "Primera vez" }))
            .EnsureSuccessStatusCode();
        var a = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Equal(memberId, (string?)a["memberId"]);
        Assert.Equal("11:15", (string?)a["time"]);
        Assert.Equal("temple", (string?)a["reason"]);
        Assert.Equal("scheduled", (string?)a["status"]);
        Assert.Equal(15, (int?)a["minutes"]);   // the reason's usual length when none is sent

        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Visitante", date = Soon(5), time = "19:45:00", minutes = 30, status = "done" }))
            .EnsureSuccessStatusCode();
        a = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Null(a["memberId"]);
        Assert.Equal("Visitante", (string?)a["name"]);
        Assert.Equal("19:45", (string?)a["time"]);
        Assert.Equal(30, (int?)a["minutes"]);
        Assert.Null(a["reason"]);
        Assert.Equal("done", (string?)a["status"]);

        (await admin.DeleteAsync($"/api/appointments/{id}")).EnsureSuccessStatusCode();
        Assert.DoesNotContain((await Payload(await admin.GetAsync("/api/appointments"))).AsArray(), x => (string?)x!["id"] == id);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/appointments/{id}")).StatusCode);
    }

    [DbFact]
    public async Task Confirmed_ByTheSecretaries_AndClearedWhenTheTimeChanges()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var id = api.NewProxy(ProxyIds.Appointment);
        var date = Soon(4);
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Confirma", date, time = "19:30" })).EnsureSuccessStatusCode();
        JsonNode Get(JsonNode list) => list.AsArray().Single(x => (string?)x!["id"] == id)!;
        var a = Get(await Payload(await admin.GetAsync("/api/appointments")));
        Assert.False((bool?)a["confirmed"]);
        Assert.Null(a["confirmedAt"]);

        // The secretary called and the person said yes.
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Confirma", date, time = "19:30", confirmed = true })).EnsureSuccessStatusCode();
        a = Get(await Payload(await admin.GetAsync("/api/appointments")));
        Assert.True((bool?)a["confirmed"]);
        var at = (long?)a["confirmedAt"];
        Assert.NotNull(at);
        Assert.False(string.IsNullOrEmpty((string?)a["confirmedBy"]));

        // Saved again (other notes, the field left out or sent again): the first mark stays.
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Confirma", date, time = "19:30", notes = "Viene con su amigo" })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Confirma", date, time = "19:30", confirmed = true })).EnsureSuccessStatusCode();
        a = Get(await Payload(await admin.GetAsync("/api/appointments")));
        Assert.True((bool?)a["confirmed"]);
        Assert.Equal(at, (long?)a["confirmedAt"]);

        // Another time needs a new call.
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Confirma", date, time = "20:00", confirmed = true })).EnsureSuccessStatusCode();
        a = Get(await Payload(await admin.GetAsync("/api/appointments")));
        Assert.True((bool?)a["confirmed"]);
        Assert.NotEqual(at, (long?)a["confirmedAt"]);
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Confirma", date, time = "20:15" })).EnsureSuccessStatusCode();
        a = Get(await Payload(await admin.GetAsync("/api/appointments")));
        Assert.False((bool?)a["confirmed"]);

        // Taken off by hand.
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Confirma", date, time = "20:15", confirmed = true })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Confirma", date, time = "20:15", confirmed = false })).EnsureSuccessStatusCode();
        a = Get(await Payload(await admin.GetAsync("/api/appointments")));
        Assert.False((bool?)a["confirmed"]);
        Assert.Null(a["confirmedBy"]);

        (await admin.DeleteAsync($"/api/appointments/{id}")).EnsureSuccessStatusCode();
    }

    [DbFact]
    public async Task Reasons_AreKeptLikeACatalog_AndOldAppointmentsKeepThem()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var code = api.NewNodeCode("r");
        (await admin.PutAsJsonAsync($"/api/appointment-reasons/{code}", new { nameEs = "Entrevista misional", nameEn = "Mission interview", minutes = 45 }))
            .EnsureSuccessStatusCode();
        var r = (await Payload(await admin.GetAsync("/api/appointment-reasons"))).AsArray().Single(x => (string?)x!["code"] == code)!;
        Assert.Equal(45, (int?)r["minutes"]);
        Assert.True((bool?)r["active"]);

        var id = api.NewProxy(ProxyIds.Appointment);
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Futuro misionero", date = Soon(2), time = "19:30", reason = code }))
            .EnsureSuccessStatusCode();

        // Deactivated: still listed (old appointments keep the label), kept by the appointment that had it, refused for others.
        (await admin.PutAsJsonAsync($"/api/appointment-reasons/{code}", new { nameEs = "Entrevista misional", active = false })).EnsureSuccessStatusCode();
        r = (await Payload(await admin.GetAsync("/api/appointment-reasons"))).AsArray().Single(x => (string?)x!["code"] == code)!;
        Assert.False((bool?)r["active"]);
        Assert.Equal("Entrevista misional", (string?)r["nameEn"]);   // empty English name: the Spanish one
        (await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Futuro misionero", date = Soon(2), time = "19:45", reason = code }))
            .EnsureSuccessStatusCode();
        var other = api.NewProxy(ProxyIds.Appointment);
        Assert.True((await Errors(await admin.PutAsJsonAsync($"/api/appointments/{other}", new { name = "Otro", date = Soon(2), time = "20:00", reason = code })))
            .ContainsKey("reason"));
    }

    [DbFact]
    public async Task DayChanges()
    {
        var admin = api.ClientFor(api.AdminEmail);
        api.TrackDay("2099-03-01");
        (await admin.PutAsJsonAsync("/api/appointment-schedule/days/2099-03-01", new { start = "10:00", end = "13:00", notes = "Desde las 10" }))
            .EnsureSuccessStatusCode();
        var s = await Payload(await admin.GetAsync("/api/appointment-schedule"));
        Assert.True(s["weekly"]!.AsArray().Count >= 1);
        var d = s["days"]!.AsArray().Single(x => (string?)x!["date"] == "2099-03-01")!;
        Assert.Equal("10:00", (string?)d["start"]);
        Assert.False((bool?)d["closed"]);

        (await admin.PutAsJsonAsync("/api/appointment-schedule/days/2099-03-01", new { closed = true, start = "10:00" })).EnsureSuccessStatusCode();
        d = (await Payload(await admin.GetAsync("/api/appointment-schedule")))["days"]!.AsArray().Single(x => (string?)x!["date"] == "2099-03-01")!;
        Assert.True((bool?)d["closed"]);
        Assert.Null(d["start"]);

        (await admin.DeleteAsync("/api/appointment-schedule/days/2099-03-01")).EnsureSuccessStatusCode();
        Assert.DoesNotContain((await Payload(await admin.GetAsync("/api/appointment-schedule")))["days"]!.AsArray(), x => (string?)x!["date"] == "2099-03-01");
        // Saved again after being taken off: the same row comes back.
        (await admin.PutAsJsonAsync("/api/appointment-schedule/days/2099-03-01", new { start = "11:00", end = "12:00" })).EnsureSuccessStatusCode();
    }

    [DbFact]
    public async Task Validation()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var errors = await Errors(await admin.PutAsJsonAsync($"/api/appointments/{api.NewProxy(ProxyIds.Appointment)}",
            new { date = "mañana", time = "25:00", minutes = 1, status = "maybe", reason = "no_such_reason" }));
        foreach (var f in new[] { "name", "date", "time", "minutes", "status", "reason" }) Assert.True(errors.ContainsKey(f), f);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/appointments/{api.NewProxy(ProxyIds.Talk)}",
            new { name = "x", date = Soon(1), time = "11:00" })).StatusCode);

        errors = await Errors(await admin.PutAsJsonAsync("/api/appointment-schedule/days/2099-03-02", new { start = "13:00", end = "11:00" }));
        Assert.True(errors.ContainsKey("end"));
        errors = await Errors(await admin.PutAsJsonAsync("/api/appointment-schedule/weekly/7", new { start = "19:30", end = "21:30", active = true }));
        Assert.True(errors.ContainsKey("weekday"));
        errors = await Errors(await admin.PutAsJsonAsync("/api/appointment-reasons/Bad Code", new { nameEs = " ", minutes = 500 }));
        foreach (var f in new[] { "code", "nameEs", "minutes" }) Assert.True(errors.ContainsKey(f), f);
    }
}
