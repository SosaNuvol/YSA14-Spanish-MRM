using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// The bishop's private notes: only a SuperAdmin with CanReadNotes, personal information, dated notes and notes from
/// an appointment, all found by member; and who can give the access. Fake data only.
/// </summary>
public class MemberNotesTests(ApiFixture api) : IClassFixture<ApiFixture>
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

    private async Task<string> NewMember(HttpClient admin)
    {
        var id = api.NewProxy(ProxyIds.Member);
        (await admin.PutAsJsonAsync($"/api/members/{id}", new { given = "Nota", surname = "Prueba" })).EnsureSuccessStatusCode();
        return id;
    }

    [DbFact]
    public async Task OnlyTheBishop()
    {
        var bishop = api.ClientFor(api.BishopEmail);
        Assert.True((bool?)(await Payload(await bishop.GetAsync("/api/me")))["notes"]);
        Assert.False((bool?)(await Payload(await api.ClientFor(api.SuperAdminEmail).GetAsync("/api/me")))["notes"]);
        Assert.Equal(HttpStatusCode.OK, (await bishop.GetAsync("/api/notes")).StatusCode);

        // Counselors (SuperAdmin without the access), secretaries (Admin) and members: never.
        foreach (var email in new[] { api.SuperAdminEmail, api.AdminEmail, api.MemberEmail })
        {
            var c = api.ClientFor(email);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/notes")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PutAsJsonAsync($"/api/notes/{api.NewProxy(ProxyIds.MemberNote)}",
                new { kind = "note", body = "x" })).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/notes")).StatusCode);
    }

    [DbFact]
    public async Task ProfileNotesAndAppointmentNotes_AreFoundByMember()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var bishop = api.ClientFor(api.BishopEmail);
        var member = await NewMember(admin);

        var profile = api.NewProxy(ProxyIds.MemberNote);
        (await bishop.PutAsJsonAsync($"/api/notes/{profile}", new { kind = "profile", memberId = member, body = "Estudia enfermería.\nMisión: Perú" })).EnsureSuccessStatusCode();
        Assert.True((await Errors(await bishop.PutAsJsonAsync($"/api/notes/{api.NewProxy(ProxyIds.MemberNote)}",
            new { kind = "profile", memberId = member, body = "otra" }))).ContainsKey("memberId"));   // one per member

        var note = api.NewProxy(ProxyIds.MemberNote);
        (await bishop.PutAsJsonAsync($"/api/notes/{note}", new { kind = "note", memberId = member, date = "2026-12-01", body = "Llamó por teléfono." })).EnsureSuccessStatusCode();

        // The secretary books the appointment; the bishop writes its notes.
        var appt = api.NewProxy(ProxyIds.Appointment);
        (await admin.PutAsJsonAsync($"/api/appointments/{appt}", new { memberId = member, date = "2026-12-13", time = "11:00", reason = "counseling" })).EnsureSuccessStatusCode();
        var apptNote = api.NewProxy(ProxyIds.MemberNote);
        (await bishop.PutAsJsonAsync($"/api/notes/{apptNote}", new { kind = "appointment", appointmentId = appt, body = "Hablamos de la escuela." })).EnsureSuccessStatusCode();
        Assert.True((await Errors(await bishop.PutAsJsonAsync($"/api/notes/{api.NewProxy(ProxyIds.MemberNote)}",
            new { kind = "appointment", appointmentId = appt, body = "otra" }))).ContainsKey("appointmentId"));   // one per appointment

        var mine = (await Payload(await bishop.GetAsync("/api/notes"))).AsArray().Where(n => (string?)n!["memberId"] == member).ToList();
        Assert.Equal(3, mine.Count);
        var a = mine.Single(n => (string?)n!["id"] == apptNote)!;
        Assert.Equal("appointment", (string?)a["kind"]);
        Assert.Equal(appt, (string?)a["appointmentId"]);
        Assert.Equal("2026-12-13", (string?)a["date"]);   // the appointment's date
        Assert.Equal("Estudia enfermería.\nMisión: Perú", (string?)mine.Single(n => (string?)n!["id"] == profile)!["body"]);

        // The secretary's appointment list never carries the bishop's notes.
        var listed = (await Payload(await admin.GetAsync("/api/appointments"))).AsArray().Single(x => (string?)x!["id"] == appt)!;
        Assert.DoesNotContain("escuela", listed.ToJsonString());

        (await bishop.DeleteAsync($"/api/notes/{note}")).EnsureSuccessStatusCode();
        Assert.DoesNotContain((await Payload(await bishop.GetAsync("/api/notes"))).AsArray(), n => (string?)n!["id"] == note);
    }

    [DbFact]
    public async Task Validation()
    {
        var bishop = api.ClientFor(api.BishopEmail);
        var errors = await Errors(await bishop.PutAsJsonAsync($"/api/notes/{api.NewProxy(ProxyIds.MemberNote)}",
            new { kind = "diary", date = "ayer", body = new string('x', 20001) }));
        foreach (var f in new[] { "kind", "date", "body", "memberId" }) Assert.True(errors.ContainsKey(f), f);
        Assert.True((await Errors(await bishop.PutAsJsonAsync($"/api/notes/{api.NewProxy(ProxyIds.MemberNote)}",
            new { kind = "appointment" }))).ContainsKey("appointmentId"));
        Assert.Equal(HttpStatusCode.BadRequest, (await bishop.PutAsJsonAsync($"/api/notes/{api.NewProxy(ProxyIds.Talk)}",
            new { kind = "note", body = "x" })).StatusCode);
    }

    [DbFact]
    public async Task OnlySomeoneWithTheAccess_CanGiveIt()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        var bishop = api.ClientFor(api.BishopEmail);
        // A counselor can not give it to themselves, nor change the bishop's role.
        Assert.True((await Errors(await super.PutAsJsonAsync("/api/app-users",
            new { email = api.SuperAdminEmail, role = "SuperAdmin", active = true, notes = true }))).ContainsKey("notes"));
        Assert.True((await Errors(await super.PutAsJsonAsync("/api/app-users",
            new { email = api.BishopEmail, role = "Admin", active = true }))).ContainsKey("role"));
        Assert.Equal(HttpStatusCode.BadRequest, (await super.DeleteAsync($"/api/app-users/{api.BishopEmail}")).StatusCode);

        // The bishop can give it to a SuperAdmin, not to an Admin, and not take it from themselves.
        Assert.True((await Errors(await bishop.PutAsJsonAsync("/api/app-users",
            new { email = api.AdminEmail, role = "Admin", active = true, notes = true }))).ContainsKey("notes"));
        Assert.True((await Errors(await bishop.PutAsJsonAsync("/api/app-users",
            new { email = api.BishopEmail, role = "SuperAdmin", active = true, notes = false }))).ContainsKey("notes"));
        var u = await Payload(await bishop.PutAsJsonAsync("/api/app-users",
            new { email = api.ManagedEmail, displayName = "Test counselor", role = "SuperAdmin", active = true, notes = true }));
        Assert.True((bool?)u["notes"]);
        u = await Payload(await bishop.PutAsJsonAsync("/api/app-users",
            new { email = api.ManagedEmail, displayName = "Test counselor", role = "SuperAdmin", active = true, notes = false }));
        Assert.False((bool?)u["notes"]);
    }

    [DbFact]
    public async Task Goals_OnePerMember_ReadByTheBishopAndTheMember()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var bishop = api.ClientFor(api.BishopEmail);
        var memberClient = api.ClientFor(api.MemberEmail);
        var member = api.NewProxy(ProxyIds.Member);
        (await admin.PutAsJsonAsync($"/api/members/{member}", new { given = "Meta", surname = "Prueba", email = api.MemberEmail.ToUpperInvariant() })).EnsureSuccessStatusCode();

        // Nobody has goals yet.
        Assert.Empty((await Payload(await memberClient.GetAsync("/api/my-goals"))).AsArray());

        var goals = api.NewProxy(ProxyIds.MemberNote);
        (await bishop.PutAsJsonAsync($"/api/notes/{goals}", new { kind = "goals", memberId = member, body = "- Leer el Libro de Mormón\n- Ir al templo" })).EnsureSuccessStatusCode();
        Assert.True((await Errors(await bishop.PutAsJsonAsync($"/api/notes/{api.NewProxy(ProxyIds.MemberNote)}",
            new { kind = "goals", memberId = member, body = "otras" }))).ContainsKey("memberId"));   // one per member

        // The bishop sees whom they are shared with: the member's email, in lower case.
        var g = (await Payload(await bishop.GetAsync("/api/notes"))).AsArray().Single(n => (string?)n!["id"] == goals)!;
        Assert.Equal("goals", (string?)g["kind"]);
        Assert.Equal(api.MemberEmail, (string?)g["shareEmail"]);

        // The member reads them; the secretary does not, neither through my-goals nor through notes.
        var mine = (await Payload(await memberClient.GetAsync("/api/my-goals"))).AsArray();
        Assert.Equal("- Leer el Libro de Mormón\n- Ir al templo", (string?)Assert.Single(mine)!["body"]);
        Assert.Equal("Meta Prueba", (string?)mine[0]!["name"]);
        Assert.Empty((await Payload(await admin.GetAsync("/api/my-goals"))).AsArray());
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/notes")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/my-goals")).StatusCode);

        // A secretary who points the member's email at their own address gets nothing: the bishop's last save decides.
        (await admin.PutAsJsonAsync($"/api/members/{member}", new { given = "Meta", surname = "Prueba", email = api.AdminEmail })).EnsureSuccessStatusCode();
        Assert.Empty((await Payload(await admin.GetAsync("/api/my-goals"))).AsArray());
        Assert.Single((await Payload(await memberClient.GetAsync("/api/my-goals"))).AsArray());

        // Deleted goals are gone for the member too.
        (await bishop.DeleteAsync($"/api/notes/{goals}")).EnsureSuccessStatusCode();
        Assert.Empty((await Payload(await memberClient.GetAsync("/api/my-goals"))).AsArray());
    }

    [DbFact]
    public async Task Goals_TheCounselorsReadThem_ButNotTheOtherNotes()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var bishop = api.ClientFor(api.BishopEmail);
        var counselor = api.ClientFor(api.SuperAdminEmail);   // SuperAdmin without CanReadNotes
        var member = await NewMember(admin);
        var goals = api.NewProxy(ProxyIds.MemberNote);
        (await bishop.PutAsJsonAsync($"/api/notes/{goals}", new { kind = "goals", memberId = member, body = "- Servir una misión" })).EnsureSuccessStatusCode();
        (await bishop.PutAsJsonAsync($"/api/notes/{api.NewProxy(ProxyIds.MemberNote)}", new { kind = "note", memberId = member, body = "privada" })).EnsureSuccessStatusCode();

        // The counselor and the bishop read every member's goals, and only the goals.
        foreach (var c in new[] { counselor, bishop })
        {
            var all = (await Payload(await c.GetAsync("/api/member-goals"))).AsArray();
            var mine = all.Single(n => (string?)n!["memberId"] == member)!;
            Assert.Equal("- Servir una misión", (string?)mine["body"]);
            Assert.DoesNotContain(all, n => (string?)n!["body"] == "privada");
        }
        // The counselor still can not read or change the bishop's notes, goals included.
        Assert.Equal(HttpStatusCode.Forbidden, (await counselor.GetAsync("/api/notes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await counselor.PutAsJsonAsync($"/api/notes/{goals}",
            new { kind = "goals", memberId = member, body = "otra" })).StatusCode);

        // Secretaries, leaders and members: never.
        foreach (var email in new[] { api.AdminEmail, api.MemberEmail })
            Assert.Equal(HttpStatusCode.Forbidden, (await api.ClientFor(email).GetAsync("/api/member-goals")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/member-goals")).StatusCode);
    }

    [DbFact]
    public async Task FollowUp_OnePerMember_TheBishopricOnly()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var bishop = api.ClientFor(api.BishopEmail);
        var counselor = api.ClientFor(api.SuperAdminEmail);   // SuperAdmin without CanReadNotes
        var member = await NewMember(admin);

        // The bishop writes it; the counselor reads it and changes it too (one row per member).
        (await bishop.PutAsJsonAsync($"/api/member-followups/{Uri.EscapeDataString(member)}", new { body = "- Cita de seguimiento" })).EnsureSuccessStatusCode();
        var all = (await Payload(await counselor.GetAsync("/api/member-followups"))).AsArray();
        Assert.Equal("- Cita de seguimiento", (string?)all.Single(n => (string?)n!["memberId"] == member)!["body"]);
        (await counselor.PutAsJsonAsync($"/api/member-followups/{Uri.EscapeDataString(member)}", new { body = "- Hecha" })).EnsureSuccessStatusCode();
        all = (await Payload(await bishop.GetAsync("/api/member-followups"))).AsArray();
        Assert.Equal("- Hecha", (string?)all.Single(n => (string?)n!["memberId"] == member)!["body"]);
        Assert.Single((await Payload(await bishop.GetAsync("/api/notes"))).AsArray(), n => (string?)n!["kind"] == "followup" && (string?)n!["memberId"] == member);

        // Secretaries and members: never. Nor does the member get it through my-goals.
        foreach (var email in new[] { api.AdminEmail, api.MemberEmail })
        {
            var c = api.ClientFor(email);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/member-followups")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PutAsJsonAsync($"/api/member-followups/{Uri.EscapeDataString(member)}", new { body = "x" })).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/member-followups")).StatusCode);
    }
}
