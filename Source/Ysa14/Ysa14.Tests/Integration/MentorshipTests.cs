using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// The Missionary Mentorship Program: only the bishopric enrolls and pairs (same gender), each person sees only their
/// part (a PM their own goals and their group's posts, a mentor their PMs, a manager their groups), the mission leader
/// reads everything, and an external manager never gets the ward directory.
/// </summary>
public class MentorshipTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private static string NewEmail(string who) => $"ysa14-test-pmm-{who}-{Guid.NewGuid():N}@example.test";

    /// <summary>A manager, a mentor (M) in their group and a PM (M) with that mentor. Answers the ids and emails.</summary>
    private async Task<(string Manager, string ManagerEmail, string Mentor, string MentorEmail, string Pm, string PmEmail)> Group()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        var (manager, mentor, pm) = (api.NewProxy(ProxyIds.MentorshipPerson), api.NewProxy(ProxyIds.MentorshipPerson), api.NewProxy(ProxyIds.MentorshipPerson));
        var (managerEmail, mentorEmail, pmEmail) = (NewEmail("em"), NewEmail("rm"), NewEmail("pm"));
        await Payload(await super.PutAsJsonAsync($"/api/mentorship/people/{manager}", new { kind = "manager", name = "Hno. Externo", email = managerEmail }));
        await Payload(await super.PutAsJsonAsync($"/api/mentorship/people/{mentor}", new { kind = "mentor", name = "Élder Retornado", email = mentorEmail, gender = "M", managerId = manager }));
        await Payload(await super.PutAsJsonAsync($"/api/mentorship/people/{pm}", new { kind = "pm", name = "Futuro Misionero", email = pmEmail, gender = "M", mentorId = mentor }));
        return (manager, managerEmail, mentor, mentorEmail, pm, pmEmail);
    }

    [DbFact]
    public async Task OnlyBishopricEnrolls_AndPairsSameGender()
    {
        var g = await Group();
        var super = api.ClientFor(api.SuperAdminEmail);
        var admin = api.ClientFor(api.AdminEmail);

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync($"/api/mentorship/people/{api.NewProxy(ProxyIds.MentorshipPerson)}",
            new { kind = "pm", name = "X", gender = "M" })).StatusCode);

        // A sister can not be paired with a brother.
        var sister = api.NewProxy(ProxyIds.MentorshipPerson);
        Assert.Equal(HttpStatusCode.BadRequest, (await super.PutAsJsonAsync($"/api/mentorship/people/{sister}",
            new { kind = "pm", name = "Hna. Futura", gender = "F", mentorId = g.Mentor })).StatusCode);
        // Without a gender a PM can not be enrolled.
        Assert.Equal(HttpStatusCode.BadRequest, (await super.PutAsJsonAsync($"/api/mentorship/people/{sister}",
            new { kind = "pm", name = "Hna. Futura" })).StatusCode);
        // One sign-in email per person.
        Assert.Equal(HttpStatusCode.BadRequest, (await super.PutAsJsonAsync($"/api/mentorship/people/{sister}",
            new { kind = "pm", name = "Hna. Futura", gender = "F", email = g.PmEmail })).StatusCode);

        // A mentor with PMs can not leave, nor change gender.
        Assert.Equal(HttpStatusCode.BadRequest, (await super.DeleteAsync($"/api/mentorship/people/{g.Mentor}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await super.PutAsJsonAsync($"/api/mentorship/people/{g.Mentor}",
            new { name = "Élder Retornado", email = g.MentorEmail, gender = "F", managerId = g.Manager })).StatusCode);

        var view = await Payload(await super.GetAsync("/api/mentorship"));
        Assert.Equal("bishopric", (string?)view["me"]!["role"]);
        var pm = view["people"]!.AsArray().Single(p => (string?)p!["id"] == g.Pm)!;
        Assert.Equal(g.Mentor, (string?)pm["mentorId"]);
    }

    [DbFact]
    public async Task PmOnByMemberGoesOnTheMissionaryBoard_WithTheirMentor()
    {
        var g = await Group();
        var super = api.ClientFor(api.SuperAdminEmail);
        var member = api.NewProxy(ProxyIds.Member);
        (await super.PutAsJsonAsync($"/api/members/{member}", new { given = "Mateo", surname = "Prueba", gender = "Masculino" })).EnsureSuccessStatusCode();

        var pm = api.NewProxy(ProxyIds.MentorshipPerson);
        // The gender comes from the roster.
        await Payload(await super.PutAsJsonAsync($"/api/mentorship/people/{pm}", new { kind = "pm", memberId = member, mentorId = g.Mentor }));

        var view = await Payload(await super.GetAsync("/api/mentorship"));
        var row = view["people"]!.AsArray().Single(p => (string?)p!["id"] == pm)!;
        Assert.Equal("Mateo Prueba", (string?)row["name"]);
        Assert.Equal("M", (string?)row["gender"]);
        Assert.Equal("interested", (string?)row["stage"]);

        var board = (await Payload(await super.GetAsync("/api/missionaries"))).AsArray();
        var candidate = board.Single(c => (string?)c!["memberId"] == member)!;
        Assert.Equal("Élder Retornado", (string?)candidate["extender"]);
    }

    [DbFact]
    public async Task MentorSetsGoals_PmChecksIn_ManagerSees_OthersDoNot()
    {
        var g = await Group();
        var mentor = api.ClientFor(g.MentorEmail);
        var pm = api.ClientFor(g.PmEmail);
        var manager = api.ClientFor(g.ManagerEmail);
        var stranger = api.ClientFor(NewEmail("stranger"));

        var goal = api.NewProxy(ProxyIds.MentorshipGoal);
        await Payload(await mentor.PutAsJsonAsync($"/api/mentorship/goals/{goal}",
            new { personId = g.Pm, title = "Leer el Libro de Mormón", category = "scripture", targetDate = "2027-03-01" }));

        // The PM can not set their own goals, but checks in and marks them done.
        Assert.Equal(HttpStatusCode.Forbidden, (await pm.PutAsJsonAsync($"/api/mentorship/goals/{api.NewProxy(ProxyIds.MentorshipGoal)}",
            new { personId = g.Pm, title = "Otra" })).StatusCode);
        var checkIn = api.NewProxy(ProxyIds.MentorshipCheckIn);
        await Payload(await pm.PostAsJsonAsync($"/api/mentorship/goals/{goal}/checkins", new { id = checkIn, note = "Leí 1 Nefi", status = "done" }));

        var pmView = await Payload(await pm.GetAsync("/api/mentorship"));
        Assert.Equal("pm", (string?)pmView["me"]!["role"]);
        var mine = pmView["goals"]!.AsArray().Single()!;
        Assert.Equal("done", (string?)mine["status"]);
        Assert.False((bool)mine["canEdit"]!);
        Assert.Equal("Leí 1 Nefi", (string?)mine["checkIns"]![0]!["note"]);
        Assert.Equal("Futuro Misionero", (string?)mine["checkIns"]![0]!["author"]);
        // The PM sees their mentor and manager, never the bishopric's notes.
        Assert.Equal(3, pmView["people"]!.AsArray().Count);

        var managerView = await Payload(await manager.GetAsync("/api/mentorship"));
        Assert.Equal("manager", (string?)managerView["me"]!["role"]);
        Assert.True((bool)managerView["goals"]!.AsArray().Single(x => (string?)x!["id"] == goal)!["canEdit"]!);
        // The manager sets goals for the mentor too.
        await Payload(await manager.PutAsJsonAsync($"/api/mentorship/goals/{api.NewProxy(ProxyIds.MentorshipGoal)}",
            new { personId = g.Mentor, title = "Estudiar Predicad Mi Evangelio cap. 3", category = "pmg" }));

        var strangerView = await Payload(await stranger.GetAsync("/api/mentorship"));
        Assert.Equal("none", (string?)strangerView["me"]!["role"]);
        Assert.Empty(strangerView["goals"]!.AsArray());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync($"/api/mentorship/goals/{goal}/checkins",
            new { id = api.NewProxy(ProxyIds.MentorshipCheckIn), note = "x" })).StatusCode);
    }

    [DbFact]
    public async Task Posts_StayInTheGroup()
    {
        var g = await Group();
        var other = await Group();
        var mentor = api.ClientFor(g.MentorEmail);
        var pm = api.ClientFor(g.PmEmail);
        var otherPm = api.ClientFor(other.PmEmail);

        var post = api.NewProxy(ProxyIds.MentorshipPost);
        await Payload(await mentor.PutAsJsonAsync($"/api/mentorship/posts/{post}",
            new { groupId = g.Mentor, kind = "scripture", scriptureRef = "Alma 26:22", body = "Quien se arrepiente y ejerce la fe..." }));
        Assert.Equal(HttpStatusCode.BadRequest, (await mentor.PutAsJsonAsync($"/api/mentorship/posts/{api.NewProxy(ProxyIds.MentorshipPost)}",
            new { groupId = g.Mentor, kind = "video", linkUrl = "javascript:alert(1)" })).StatusCode);
        // Not to another mentor's group, and PMs do not post.
        Assert.Equal(HttpStatusCode.Forbidden, (await mentor.PutAsJsonAsync($"/api/mentorship/posts/{api.NewProxy(ProxyIds.MentorshipPost)}",
            new { groupId = other.Mentor, body = "Hola" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pm.PutAsJsonAsync($"/api/mentorship/posts/{api.NewProxy(ProxyIds.MentorshipPost)}",
            new { groupId = g.Mentor, body = "Hola" })).StatusCode);

        Assert.Contains((await Payload(await pm.GetAsync("/api/mentorship")))["posts"]!.AsArray(), p => (string?)p!["id"] == post);
        Assert.DoesNotContain((await Payload(await otherPm.GetAsync("/api/mentorship")))["posts"]!.AsArray(), p => (string?)p!["id"] == post);
        Assert.Equal(HttpStatusCode.Forbidden, (await pm.DeleteAsync($"/api/mentorship/posts/{post}")).StatusCode);
        (await mentor.DeleteAsync($"/api/mentorship/posts/{post}")).EnsureSuccessStatusCode();
    }

    [DbFact]
    public async Task ExternalManager_NeverGetsTheDirectory()
    {
        var g = await Group();
        var manager = api.ClientFor(g.ManagerEmail);
        // Access:RequireListed is off in this fixture: an unlisted email would be a Member, but not someone who is only in the program.
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync("/api/members")).StatusCode);
        (await manager.GetAsync("/api/mentorship")).EnsureSuccessStatusCode();
    }

    [DbFact]
    public async Task MissionLeader_ReadsEverything_ChangesNothing()
    {
        var g = await Group();
        var super = api.ClientFor(api.SuperAdminEmail);
        await Payload(await super.PutAsJsonAsync("/api/app-users",
            new { email = api.ManagedEmail, displayName = "Líder misional", role = "Leader", active = true, mentorship = true }));
        var leader = api.ClientFor(api.ManagedEmail);

        Assert.True((bool)(await Payload(await leader.GetAsync("/api/me")))["mentorship"]!);
        var view = await Payload(await leader.GetAsync("/api/mentorship"));
        Assert.Equal("leader", (string?)view["me"]!["role"]);
        Assert.Contains(view["people"]!.AsArray(), p => (string?)p!["id"] == g.Pm);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PutAsJsonAsync($"/api/mentorship/goals/{api.NewProxy(ProxyIds.MentorshipGoal)}",
            new { personId = g.Pm, title = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PutAsJsonAsync($"/api/mentorship/people/{api.NewProxy(ProxyIds.MentorshipPerson)}",
            new { kind = "manager", name = "X" })).StatusCode);
    }

    [DbFact]
    public async Task WhatsAppReminders_OnlyWhoAgreed_WithTheirActiveGoals_OncePerWeek()
    {
        var g = await Group();
        var super = api.ClientFor(api.SuperAdminEmail);
        var pm = api.ClientFor(g.PmEmail);
        var mentor = api.ClientFor(g.MentorEmail);
        var manager = api.ClientFor(g.ManagerEmail);
        var phone = "555" + Random.Shared.Next(1000000, 9999999);
        var e164 = "+1" + phone;

        // No number yet: the reminder can not be turned on; a number that is not one is refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await pm.PutAsJsonAsync("/api/mentorship/me/reminders", new { on = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await pm.PutAsJsonAsync("/api/mentorship/me/reminders", new { on = true, phone = "12" })).StatusCode);
        var mine = await Payload(await pm.PutAsJsonAsync("/api/mentorship/me/reminders", new { on = true, phone }));
        Assert.True((bool?)mine["whatsApp"]);
        // Managers have no goals, so no reminders.
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.PutAsJsonAsync("/api/mentorship/me/reminders", new { on = true, phone })).StatusCode);

        // The PM and the bishopric see it; the mentor does not.
        var view = await Payload(await pm.GetAsync("/api/mentorship"));
        Assert.True((bool?)view["remindersOn"]);
        Assert.True((bool?)view["people"]!.AsArray().Single(p => (string?)p!["id"] == g.Pm)!["whatsApp"]);
        var mentorView = await Payload(await mentor.GetAsync("/api/mentorship"));
        Assert.Null(mentorView["people"]!.AsArray().Single(p => (string?)p!["id"] == g.Pm)!["whatsApp"]);

        // No active goals: nothing is sent.
        Assert.Equal("no-goals", (string?)await Payload(await super.PostAsync($"/api/mentorship/people/{g.Pm}/remind", null)));
        Assert.Empty(api.WhatsApp.SentTo(e164));

        await Payload(await mentor.PutAsJsonAsync($"/api/mentorship/goals/{api.NewProxy(ProxyIds.MentorshipGoal)}",
            new { personId = g.Pm, title = "Leer el\nLibro de Mormón", category = "scripture" }));
        await Payload(await mentor.PutAsJsonAsync($"/api/mentorship/goals/{api.NewProxy(ProxyIds.MentorshipGoal)}",
            new { personId = g.Pm, title = "Ir al templo", category = "temple", status = "done" }));
        // Only the bishopric sends one by hand.
        Assert.Equal(HttpStatusCode.Forbidden, (await mentor.PostAsync($"/api/mentorship/people/{g.Pm}/remind", null)).StatusCode);
        Assert.Equal("sent", (string?)await Payload(await super.PostAsync($"/api/mentorship/people/{g.Pm}/remind", null)));
        var sent = Assert.Single(api.WhatsApp.SentTo(e164));
        Assert.Equal(["Futuro", "1", "Leer el Libro de Mormón"], sent.Parameters);

        // The job answers only the Worker's schedule, and does not remind the same week twice.
        Assert.Equal(HttpStatusCode.NotFound, (await api.JobClient(key: false).PostAsync("/api/jobs/mentorship-reminders", null)).StatusCode);
        var run = await api.JobClient().PostAsync("/api/jobs/mentorship-reminders", null);
        Assert.Equal(HttpStatusCode.OK, run.StatusCode);
        Assert.Single(api.WhatsApp.SentTo(e164));

        // Turned off: the bishopric can not send it either.
        await Payload(await pm.PutAsJsonAsync("/api/mentorship/me/reminders", new { on = false }));
        Assert.Equal(HttpStatusCode.BadRequest, (await super.PostAsync($"/api/mentorship/people/{g.Pm}/remind", null)).StatusCode);
    }
}
