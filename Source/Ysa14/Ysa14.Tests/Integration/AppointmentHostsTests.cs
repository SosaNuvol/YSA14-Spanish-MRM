using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// Counselors who receive appointments: set in Accesos, the secretaries give them appointments, and a counselor sees
/// and keeps only their own. Fake data only (dates in 2099). The real counselors' codes are put back at the end.
/// </summary>
public class AppointmentHostsTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private const string Day = "2099-05-03";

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

    private static async Task<JsonNode?> Find(HttpClient c, string id) =>
        (await Payload(await c.GetAsync("/api/appointments"))).AsArray().FirstOrDefault(x => (string?)x!["id"] == id);

    /// <summary>The counselor codes held now by people who are not test users (Dev data), to put back afterwards.</summary>
    private static List<(Guid Key, string Code)> RealHolders()
    {
        using var cn = new SqlConnection(ApiFixture.ConnectionString);
        cn.Open();
        using var cmd = new SqlCommand("SELECT UserKey, AppointmentHost FROM YSA.AppUsers WHERE AppointmentHost IS NOT NULL AND Email NOT LIKE 'ysa14-test-%'", cn);
        using var r = cmd.ExecuteReader();
        var list = new List<(Guid, string)>();
        while (r.Read()) list.Add((r.GetGuid(0), r.GetString(1)));
        return list;
    }

    private static void PutBack(List<(Guid Key, string Code)> holders)
    {
        using var cn = new SqlConnection(ApiFixture.ConnectionString);
        cn.Open();
        using (var clear = new SqlCommand("UPDATE YSA.AppUsers SET AppointmentHost = NULL WHERE AppointmentHost IS NOT NULL AND Email LIKE 'ysa14-test-%'", cn))
            clear.ExecuteNonQuery();
        foreach (var (key, code) in holders)
        {
            using var cmd = new SqlCommand("UPDATE YSA.AppUsers SET AppointmentHost = @c WHERE UserKey = @k", cn);
            cmd.Parameters.AddWithValue("@c", code);
            cmd.Parameters.AddWithValue("@k", key);
            cmd.ExecuteNonQuery();
        }
    }

    [DbFact]
    public async Task Counselors_ReceiveAppointments_AndSeeOnlyTheirOwn()
    {
        var bishop = api.ClientFor(api.BishopEmail);
        var admin = api.ClientFor(api.AdminEmail);
        var counselor = api.ClientFor(api.SuperAdminEmail);   // a SuperAdmin without the bishop's notes
        var holders = RealHolders();
        try
        {
            // A Leader who receives nothing still has no Citas tab.
            await Payload(await bishop.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Leader", role = "Leader", active = true }));
            var leader = api.ClientFor(api.ManagedEmail);
            Assert.Equal(HttpStatusCode.Forbidden, (await leader.GetAsync("/api/appointments")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await leader.GetAsync("/api/appointment-hosts")).StatusCode);

            // Codes: only counselor1 / counselor2, and only for SuperAdmin, Admin or Leader.
            Assert.True((await Errors(await bishop.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, role = "Leader", active = true, host = "counselor9" }))).ContainsKey("host"));
            Assert.True((await Errors(await bishop.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, role = "Member", active = true, host = "counselor2" }))).ContainsKey("host"));

            var saved = await Payload(await bishop.PutAsJsonAsync("/api/app-users", new { email = api.SuperAdminEmail, displayName = "Test super", role = "SuperAdmin", active = true, host = "counselor1" }));
            Assert.Equal("counselor1", (string?)saved["host"]);

            var me = await Payload(await counselor.GetAsync("/api/me"));
            Assert.Equal("counselor1", (string?)me["host"]);
            Assert.True((bool?)me["ownAppointments"]);
            Assert.False((bool?)(await Payload(await bishop.GetAsync("/api/me")))["ownAppointments"]);
            Assert.False((bool?)(await Payload(await admin.GetAsync("/api/me")))["ownAppointments"]);

            var hosts = (await Payload(await admin.GetAsync("/api/appointment-hosts"))).AsArray();
            var key = (string)hosts.Single(h => (string?)h!["host"] == "counselor1")!["key"]!;
            Assert.Equal("Test super", (string?)hosts.Single(h => (string?)h!["host"] == "counselor1")!["name"]);
            Assert.Null(hosts.Single(h => (string?)h!["host"] == "counselor1")!["email"]);

            // The secretary books one with the bishop and one with the counselor.
            var withBishop = api.NewProxy(ProxyIds.Appointment);
            var withCounselor = api.NewProxy(ProxyIds.Appointment);
            (await admin.PutAsJsonAsync($"/api/appointments/{withBishop}", new { name = "Con Obispo", date = Day, time = "11:00" })).EnsureSuccessStatusCode();
            (await admin.PutAsJsonAsync($"/api/appointments/{withCounselor}", new { name = "Con Consejero", date = Day, time = "11:00", host = key })).EnsureSuccessStatusCode();
            Assert.True((await Errors(await admin.PutAsJsonAsync($"/api/appointments/{api.NewProxy(ProxyIds.Appointment)}", new { name = "X", date = Day, time = "12:00", host = "nobody" }))).ContainsKey("host"));
            Assert.True((await Errors(await admin.PutAsJsonAsync($"/api/appointments/{api.NewProxy(ProxyIds.Appointment)}", new { name = "X", date = Day, time = "12:00", host = Guid.NewGuid().ToString() }))).ContainsKey("host"));
            Assert.Equal(key, (string?)(await Find(admin, withCounselor))!["host"]);
            Assert.Null((string?)(await Find(admin, withBishop))!["host"]);

            // The counselor sees only theirs, and can not touch the bishop's.
            Assert.NotNull(await Find(counselor, withCounselor));
            Assert.Null(await Find(counselor, withBishop));
            Assert.Equal(HttpStatusCode.NotFound, (await counselor.PutAsJsonAsync($"/api/appointments/{withBishop}", new { name = "Cambio", date = Day, time = "11:00" })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await counselor.DeleteAsync($"/api/appointments/{withBishop}")).StatusCode);
            Assert.Equal("Con Obispo", (string?)(await Find(admin, withBishop))!["name"]);

            // What they save stays theirs, even when they try to give it to the bishop.
            (await counselor.PutAsJsonAsync($"/api/appointments/{withCounselor}", new { name = "Con Consejero", date = Day, time = "11:30", host = "" })).EnsureSuccessStatusCode();
            Assert.Equal(key, (string?)(await Find(admin, withCounselor))!["host"]);
            var own = api.NewProxy(ProxyIds.Appointment);
            (await counselor.PutAsJsonAsync($"/api/appointments/{own}", new { name = "Propia", date = Day, time = "12:00" })).EnsureSuccessStatusCode();
            Assert.Equal(key, (string?)(await Find(admin, own))!["host"]);

            // They read the reasons and the hours, but do not change them.
            Assert.Equal(HttpStatusCode.OK, (await counselor.GetAsync("/api/appointment-reasons")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await counselor.GetAsync("/api/appointment-schedule")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await counselor.PutAsJsonAsync($"/api/appointment-reasons/{api.NewNodeCode("h")}", new { nameEs = "x", nameEn = "x" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await counselor.PutAsJsonAsync($"/api/appointment-schedule/days/{api.TrackDay(Day)}", new { closed = true })).StatusCode);

            // A Leader can be a counselor too. Giving them counselor1 takes it from the first one.
            Assert.Equal("counselor1", (string?)(await Payload(await bishop.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Leader", role = "Leader", active = true, host = "counselor1" })))["host"]);
            var users = (await Payload(await bishop.GetAsync("/api/app-users"))).AsArray();
            Assert.Equal("", (string?)users.Single(u => (string?)u!["email"] == api.SuperAdminEmail)!["host"]);
            Assert.True((bool?)(await Payload(await leader.GetAsync("/api/me")))["ownAppointments"]);
            Assert.Null(await Find(leader, withCounselor));   // still the first counselor's

            // Without a code, the SuperAdmin sees every appointment again; the old ones keep their counselor.
            Assert.False((bool?)(await Payload(await counselor.GetAsync("/api/me")))["ownAppointments"]);
            Assert.NotNull(await Find(counselor, withBishop));
            (await admin.PutAsJsonAsync($"/api/appointments/{withCounselor}", new { name = "Con Consejero", date = Day, time = "11:30", host = key })).EnsureSuccessStatusCode();
            Assert.Equal(key, (string?)(await Find(admin, withCounselor))!["host"]);
            Assert.True((await Errors(await admin.PutAsJsonAsync($"/api/appointments/{withBishop}", new { name = "Con Obispo", date = Day, time = "11:00", host = key }))).ContainsKey("host"));

            // Changing the role to Member ends it.
            await Payload(await bishop.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Leader", role = "Member", active = true }));
            Assert.DoesNotContain((await Payload(await admin.GetAsync("/api/appointment-hosts"))).AsArray(), h => (string?)h!["name"] == "Test Leader");
        }
        finally
        {
            PutBack(holders);
        }
    }
}
