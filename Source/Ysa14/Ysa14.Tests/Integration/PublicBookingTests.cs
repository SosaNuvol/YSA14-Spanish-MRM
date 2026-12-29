using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// The public request page (/cita): only through the Worker's key, free times without names, a request the
/// secretaries approve or move, and the person's private status link. Fake data only, on Wednesdays in 2099 (no
/// weekly hours) and requests tracked by their tokens, deleted at the end.
/// </summary>
public class PublicBookingTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private static async Task<JsonObject> Errors(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == HttpStatusCode.BadRequest, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["validationErrors"]!.AsObject();
    }

    // Each test gets its own Wednesday, so their requests never meet.
    private static int _week = Random.Shared.Next(0, 20);

    /// <summary>A Wednesday in 2099 with hours 15:00-16:00 set as a one-day change.</summary>
    private async Task<string> OpenWednesdayAsync()
    {
        var d = new DateTime(2099, 1, 7).AddDays(7 * Interlocked.Increment(ref _week));
        var date = api.TrackDay(d.ToString("yyyy-MM-dd"));
        var admin = api.ClientFor(api.AdminEmail);
        await Payload(await admin.PutAsJsonAsync($"/api/appointment-schedule/days/{date}", new { start = "15:00", end = "16:00", closed = false }));
        return date;
    }

    // A different fictional number (555-0100 to 555-0199, area codes 801 and 385) on each call, so two tests in the same
    // run never share a phone: a shared one could trip the two-waiting-requests-per-phone limit early.
    private static int _phone = Random.Shared.Next(0, 200);
    private static string Phone()
    {
        var n = (int)((uint)Interlocked.Increment(ref _phone) % 200);
        return $"{(n < 100 ? "801" : "385")}-555-01{n % 100:D2}";
    }
    private static string Email() => $"ysa14-test-cita-{Guid.NewGuid():N}@example.test";

    private static JsonNode? Day(JsonNode slots, string date) =>
        slots["days"]!.AsArray().SingleOrDefault(x => (string?)x!["date"] == date);

    [DbFact]
    public async Task OnlyThroughTheWorker()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await api.PublicClient(key: false).GetAsync("/api/public/citas/slots")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.PublicClient(key: false).PostAsJsonAsync("/api/public/citas", new { name = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.PublicClient().GetAsync("/api/public/citas/slots")).StatusCode);
        // Nobody signs in, and the secretaries' own endpoints stay closed to the public visitor.
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.PublicClient().GetAsync("/api/appointments")).StatusCode);
    }

    [DbFact]
    public async Task Request_Propose_Accept_Cancel()
    {
        var date = await OpenWednesdayAsync();
        var visitor = api.PublicClient();

        var slots = await Payload(await visitor.GetAsync($"/api/public/citas/slots?from={date}"));
        var reasons = slots["reasons"]!.AsArray();
        Assert.Contains(reasons, r => (string?)r!["code"] == "temple");
        Assert.DoesNotContain(reasons, r => (string?)r!["code"] == "calling");   // the bishopric calls those
        var free = Day(slots, date)!["free"]!.AsArray();
        Assert.Equal("15:00", (string?)free[0]!["from"]);
        Assert.Equal("16:00", (string?)free[0]!["to"]);

        var phone = Phone();
        var token = (string)(await Payload(await visitor.PostAsJsonAsync("/api/public/citas", new
        {
            name = "Prueba Pública", phone, email = Email(), channel = "whatsapp", reason = "temple", date, time = "15:00", message = "Primera vez",
        })))["token"]!;
        api.TrackToken(token);

        // The time is taken now; the free times never say by whom.
        slots = await Payload(await visitor.GetAsync($"/api/public/citas/slots?from={date}"));
        Assert.Equal("15:15", (string?)Day(slots, date)!["free"]![0]!["from"]);
        Assert.DoesNotContain("Prueba", slots.ToJsonString());
        var taken = await Errors(await api.PublicClient().PostAsJsonAsync("/api/public/citas", new
        {
            name = "Otra Persona", phone = Phone(), email = Email(), channel = "sms", reason = "temple", date, time = "15:00",
        }));
        Assert.True(taken.ContainsKey("time"));

        // The secretaries see it with the contact and the message.
        var admin = api.ClientFor(api.AdminEmail);
        var a = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray().Single(x => (string?)x!["token"] == token)!;
        api.Track((string)a["id"]!);
        Assert.Equal("requested", (string?)a["status"]);
        Assert.Equal("Prueba Pública", (string?)a["name"]);
        Assert.Equal(phone, (string?)a["phone"]);
        Assert.Equal("whatsapp", (string?)a["channel"]);
        Assert.Equal("Primera vez", (string?)a["message"]);
        Assert.NotNull(a["requested"]);

        var status = await Payload(await visitor.GetAsync($"/api/public/citas/{token}"));
        Assert.Equal("requested", (string?)status["status"]);
        Assert.Equal("Prueba", (string?)status["name"]);
        Assert.True((bool)status["canCancel"]!);
        Assert.False((bool)status["canAccept"]!);
        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.PostAsync($"/api/public/citas/{token}/accept", null)).StatusCode);

        // They propose 15:30 instead; the person accepts it from the link.
        await Payload(await admin.PutAsJsonAsync($"/api/appointments/{a["id"]}", new
        {
            name = "Prueba Pública", date, time = "15:30", reason = "temple", status = "proposed", phone, channel = "whatsapp", notified = "proposed",
        }));
        status = await Payload(await visitor.GetAsync($"/api/public/citas/{token}"));
        Assert.Equal("proposed", (string?)status["status"]);
        Assert.Equal("15:30", (string?)status["time"]);
        Assert.True((bool)status["canAccept"]!);
        status = await Payload(await visitor.PostAsync($"/api/public/citas/{token}/accept", null));
        Assert.Equal("scheduled", (string?)status["status"]);
        a = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray().Single(x => (string?)x!["token"] == token)!;
        Assert.Equal("scheduled", (string?)a["status"]);
        Assert.Equal("Primera vez", (string?)a["message"]);   // the secretaries' save keeps what the person wrote

        // Cancelling frees the time again.
        status = await Payload(await visitor.PostAsync($"/api/public/citas/{token}/cancel", null));
        Assert.Equal("cancelled", (string?)status["status"]);
        Assert.False((bool)status["canCancel"]!);
        slots = await Payload(await visitor.GetAsync($"/api/public/citas/slots?from={date}"));
        Assert.Equal("15:00", (string?)Day(slots, date)!["free"]![0]!["from"]);
        Assert.Equal("16:00", (string?)Day(slots, date)!["free"]![0]!["to"]);
    }

    [DbFact]
    public async Task Validation()
    {
        var date = await OpenWednesdayAsync();
        // A new visitor for each request: one visitor may send 5 requests an hour.
        HttpClient V() => api.PublicClient();
        var e = await Errors(await V().PostAsJsonAsync("/api/public/citas", new { channel = "whatsapp", reason = "temple", date, time = "15:00" }));
        Assert.True(e.ContainsKey("name"));
        Assert.True(e.ContainsKey("phone"));   // phone and email are both required
        Assert.True(e.ContainsKey("email"));
        e = await Errors(await V().PostAsJsonAsync("/api/public/citas", new { name = "X", phone = Phone(), channel = "whatsapp", reason = "temple", date, time = "15:00" }));
        Assert.True(e.ContainsKey("email"));   // a phone alone is not enough
        e = await Errors(await V().PostAsJsonAsync("/api/public/citas", new { name = "X", email = Email(), channel = "email", reason = "temple", date, time = "15:00" }));
        Assert.True(e.ContainsKey("phone"));   // nor an email alone
        e = await Errors(await V().PostAsJsonAsync("/api/public/citas", new { name = "X", phone = Phone(), email = "no-es-correo", channel = "email", reason = "temple", date, time = "15:00" }));
        Assert.True(e.ContainsKey("email"));
        e = await Errors(await V().PostAsJsonAsync("/api/public/citas", new { name = "X", phone = Phone(), email = Email(), channel = "pigeon", reason = "calling", date, time = "15:00" }));
        Assert.True(e.ContainsKey("channel"));
        Assert.True(e.ContainsKey("reason"));   // not a reason members may pick
        e = await Errors(await V().PostAsJsonAsync("/api/public/citas", new { name = "X", phone = Phone(), email = Email(), channel = "sms", reason = "temple", date, time = "17:00" }));
        Assert.True(e.ContainsKey("time"));   // outside the day's hours
        e = await Errors(await V().PostAsJsonAsync("/api/public/citas", new { name = "X", phone = Phone(), email = Email(), channel = "sms", reason = "temple", date = DateTime.Today.ToString("yyyy-MM-dd"), time = "15:00" }));
        Assert.True(e.ContainsKey("date"));   // not today: from tomorrow on
        await Errors(await V().PostAsJsonAsync("/api/public/citas", new { name = "Bot", phone = Phone(), email = Email(), channel = "sms", reason = "temple", date, time = "15:00", website = "http://spam" }));
        Assert.Equal(HttpStatusCode.NotFound, (await V().GetAsync($"/api/public/citas/{Guid.NewGuid():N}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await V().GetAsync("/api/public/citas/not-a-token")).StatusCode);
    }

    [DbFact]
    public async Task ABlockedDay_IsShownClosed_AndCancelsWhoWasComing()
    {
        var date = await OpenWednesdayAsync();
        var admin = api.ClientFor(api.AdminEmail);
        var visitor = api.PublicClient();

        // Two people are coming: one asked on the page, one the secretaries booked. A third was already cancelled.
        var phone = Phone();
        var token = api.TrackToken((string)(await Payload(await visitor.PostAsJsonAsync("/api/public/citas", new
        {
            name = "Día Cerrado", phone, email = Email(), channel = "whatsapp", reason = "temple", date, time = "15:00",
        })))["token"]!);
        var booked = api.NewProxy(ProxyIds.Appointment);
        await Payload(await admin.PutAsJsonAsync($"/api/appointments/{booked}", new { name = "Reservada Prueba", date, time = "15:30", status = "scheduled", notified = "scheduled", notes = "Trae su recomendación" }));
        var gone = api.NewProxy(ProxyIds.Appointment);
        await Payload(await admin.PutAsJsonAsync($"/api/appointments/{gone}", new { name = "Ya Cancelada", date, time = "15:45", status = "cancelled" }));
        var list = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray();
        var asked = (string)list.Single(x => (string?)x!["token"] == token)!["id"]!;
        api.Track(asked);

        // The bishop blocks the day, cancelling both (and the one already cancelled stays as it was).
        await Payload(await admin.PutAsJsonAsync($"/api/appointment-schedule/days/{date}", new { closed = true, notes = "Nochevieja", cancel = new[] { asked, booked, gone } }));
        list = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray();
        JsonNode A(string id) => list.Single(x => (string?)x!["id"] == id)!;
        Assert.Equal("cancelled", (string?)A(asked)["status"]);
        Assert.Equal("cancelled", (string?)A(booked)["status"]);
        // Nobody was told yet: they wait in Por avisar.
        Assert.Equal("scheduled", (string?)A(booked)["notified"]);
        Assert.NotEqual("cancelled", (string?)A(asked)["notified"]);
        Assert.Contains("Trae su recomendación", (string?)A(booked)["notes"]);
        Assert.Contains("día sin citas (Nochevieja)", (string?)A(booked)["notes"]);
        Assert.DoesNotContain("día sin citas", (string?)A(gone)["notes"] ?? "");

        // The page lists the day as closed (without the note) and refuses a request for it.
        var slots = await Payload(await visitor.GetAsync($"/api/public/citas/slots?from={date}"));
        Assert.Null(Day(slots, date));
        Assert.Contains(slots["closed"]!.AsArray(), d => (string?)d == date);
        Assert.DoesNotContain("Nochevieja", slots.ToJsonString());
        var e = await Errors(await api.PublicClient().PostAsJsonAsync("/api/public/citas", new
        {
            name = "Otra Persona", phone = Phone(), email = Email(), channel = "sms", reason = "temple", date, time = "15:00",
        }));
        Assert.Contains("no appointments", e["date"]!.ToJsonString());

        // The person's link says the day is blocked.
        var status = await Payload(await visitor.GetAsync($"/api/public/citas/{token}"));
        Assert.Equal("cancelled", (string?)status["status"]);
        Assert.True((bool)status["dayClosed"]!);
        Assert.False((bool)status["canAccept"]!);

        // Back to the usual hours: open again, and the page no longer calls it closed.
        await Payload(await admin.PutAsJsonAsync($"/api/appointment-schedule/days/{date}", new { start = "15:00", end = "16:00", closed = false }));
        slots = await Payload(await visitor.GetAsync($"/api/public/citas/slots?from={date}"));
        Assert.NotNull(Day(slots, date));
        Assert.DoesNotContain(slots["closed"]!.AsArray(), d => (string?)d == date);
        status = await Payload(await visitor.GetAsync($"/api/public/citas/{token}"));
        Assert.False((bool)status["dayClosed"]!);
    }

    [DbFact]
    public async Task APersonMayHaveTwoRequestsWaiting()
    {
        var date = await OpenWednesdayAsync();
        var phone = Phone();
        var visitor = api.PublicClient();
        foreach (var time in new[] { "15:00", "15:20" })
            api.TrackToken((string)(await Payload(await visitor.PostAsJsonAsync("/api/public/citas", new { name = "Tres Veces", phone, email = Email(), channel = "sms", reason = "tithing", date, time })))["token"]!);
        var e = await Errors(await visitor.PostAsJsonAsync("/api/public/citas", new { name = "Tres Veces", phone = "+1 " + phone, email = Email(), channel = "sms", reason = "tithing", date, time = "15:40" }));
        Assert.True(e.ContainsKey("phone"));
    }

    [DbFact]
    public async Task ThePersonSaysWhatTheAppointmentIsFor()
    {
        var date = await OpenWednesdayAsync();
        var admin = api.ClientFor(api.AdminEmail);
        var visitor = api.PublicClient();

        // The secretaries book it without a reason; the page brings the link's token so it can send it right away.
        var id = api.NewProxy(ProxyIds.Appointment);
        var token = api.TrackToken(Guid.NewGuid().ToString("N"));
        await Payload(await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Motivo Prueba", date, time = "15:00", token }));
        var a = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Equal(token, (string?)a["token"]);
        Assert.Null(a["reasonAnswered"]);
        // The token never changes once set.
        await Payload(await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Motivo Prueba", date, time = "15:00", token = Guid.NewGuid().ToString("N") }));
        a = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Equal(token, (string?)a["token"]);

        var status = await Payload(await visitor.GetAsync($"/api/public/citas/{token}"));
        Assert.True((bool)status["canSetReason"]!);
        Assert.False((bool)status["reasonAnswered"]!);
        var reasons = status["reasons"]!.AsArray();
        Assert.Contains(reasons, r => (string?)r!["code"] == "other");
        Assert.DoesNotContain(reasons, r => (string?)r!["code"] == "calling");

        // "Otro" needs their own words; a reason only the bishopric gives is refused.
        var e = await Errors(await visitor.PostAsJsonAsync($"/api/public/citas/{token}/reason", new { reason = "other", detail = "  " }));
        Assert.True(e.ContainsKey("detail"));
        e = await Errors(await visitor.PostAsJsonAsync($"/api/public/citas/{token}/reason", new { reason = "calling" }));
        Assert.True(e.ContainsKey("reason"));
        e = await Errors(await visitor.PostAsJsonAsync($"/api/public/citas/{token}/reason", new { reason = "other", detail = new string('x', 501) }));
        Assert.True(e.ContainsKey("detail"));

        status = await Payload(await visitor.PostAsJsonAsync($"/api/public/citas/{token}/reason", new { reason = "other", detail = "Quiero hablar de mi misión" }));
        Assert.Equal("other", (string?)status["reason"]);
        Assert.Equal("Quiero hablar de mi misión", (string?)status["reasonDetail"]);
        Assert.True((bool)status["reasonAnswered"]!);

        // The secretaries see the answer; the length they booked stays.
        a = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray().Single(x => (string?)x!["id"] == id)!;
        Assert.Equal("other", (string?)a["reason"]);
        Assert.Equal("Quiero hablar de mi misión", (string?)a["reasonDetail"]);
        Assert.NotNull(a["reasonAnswered"]);
        Assert.Equal(15, (int?)a["minutes"]);

        // A listed reason needs no words of their own.
        status = await Payload(await visitor.PostAsJsonAsync($"/api/public/citas/{token}/reason", new { reason = "temple" }));
        Assert.Equal("temple", (string?)status["reason"]);
        Assert.Null(status["reasonDetail"]);

        // A reason only the bishopric gives stays theirs: the person can no longer change it.
        await Payload(await admin.PutAsJsonAsync($"/api/appointments/{id}", new { name = "Motivo Prueba", date, time = "15:00", reason = "calling" }));
        status = await Payload(await visitor.GetAsync($"/api/public/citas/{token}"));
        Assert.False((bool)status["canSetReason"]!);
        Assert.Null(status["reason"]);
        Assert.Null(status["reasons"]);
        await Errors(await visitor.PostAsJsonAsync($"/api/public/citas/{token}/reason", new { reason = "temple" }));
    }

    [DbFact]
    public async Task TheRequestAsksForTheCurrentAddress()
    {
        var date = await OpenWednesdayAsync();
        HttpClient V() => api.PublicClient();

        // "It changed" needs at least the street and the city.
        var e = await Errors(await V().PostAsJsonAsync("/api/public/citas", new
        {
            name = "Nueva Dirección", phone = Phone(), email = Email(), channel = "sms", reason = "temple", date, time = "15:00",
            addressCurrent = false, address = new { state = "UT" },
        }));
        Assert.True(e.ContainsKey("address.street1"));
        Assert.True(e.ContainsKey("address.city"));

        // The new address comes with the request; the secretaries see it, and the member is not changed.
        var moved = (string)(await Payload(await V().PostAsJsonAsync("/api/public/citas", new
        {
            name = "Nueva Dirección", phone = Phone(), email = Email(), channel = "sms", reason = "temple", date, time = "15:00",
            addressCurrent = false, address = new { street1 = "123 N 400 E", street2 = "Apt 5", city = "Orem", state = "UT", postalCode = "84057" },
        })))["token"]!;
        api.TrackToken(moved);
        var same = (string)(await Payload(await V().PostAsJsonAsync("/api/public/citas", new
        {
            name = "Misma Dirección", phone = Phone(), email = Email(), channel = "sms", reason = "temple", date, time = "15:30",
            addressCurrent = true, address = new { street1 = "ignored", city = "ignored" },
        })))["token"]!;
        api.TrackToken(same);

        var admin = api.ClientFor(api.AdminEmail);
        var all = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray();
        var a = all.Single(x => (string?)x!["token"] == moved)!;
        api.Track((string)a["id"]!);
        Assert.False((bool?)a["addressCurrent"]);
        Assert.Equal("123 N 400 E", (string?)a["newAddress"]!["street1"]);
        Assert.Equal("Apt 5", (string?)a["newAddress"]!["street2"]);
        Assert.Equal("Orem", (string?)a["newAddress"]!["city"]);
        Assert.Equal("84057", (string?)a["newAddress"]!["postalCode"]);
        var b = all.Single(x => (string?)x!["token"] == same)!;
        api.Track((string)b["id"]!);
        Assert.True((bool?)b["addressCurrent"]);
        Assert.Null(b["newAddress"]);

        // The private link never shows it back.
        var status = await Payload(await V().GetAsync($"/api/public/citas/{moved}"));
        Assert.DoesNotContain("400 E", status.ToJsonString());
    }
}
