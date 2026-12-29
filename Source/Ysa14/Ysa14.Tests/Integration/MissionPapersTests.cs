using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// Mission papers: doctors and dentists sign up and wait for the bishopric; future missionaries only see approved ones,
/// pick one, and review them; the provider sees only who picked them and uploads the form; only the bishopric, the
/// clerks, the future missionary and the uploader open a completed form; a clerk's download marks it retrieved; only the
/// bishopric, the clerks and the uploader see a provider's invoice.
/// </summary>
public class MissionPapersTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private static string NewEmail(string who) => $"ysa14-test-papers-{who}-{Guid.NewGuid():N}@example.test";

    /// <summary>The smallest thing that sniffs as a PDF.</summary>
    private static ByteArrayContent Pdf(string text = "exam")
    {
        var c = new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n% " + text + "\n%%EOF"));
        c.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return c;
    }

    /// <summary>A mentor (M) and a PM (M) with that mentor. Answers the ids and emails.</summary>
    private async Task<(string Mentor, string MentorEmail, string Pm, string PmEmail)> Group()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        var (mentor, pm) = (api.NewProxy(ProxyIds.MentorshipPerson), api.NewProxy(ProxyIds.MentorshipPerson));
        var (mentorEmail, pmEmail) = (NewEmail("rm"), NewEmail("pm"));
        await Payload(await super.PutAsJsonAsync($"/api/mentorship/people/{mentor}", new { kind = "mentor", name = "Élder Retornado", email = mentorEmail, gender = "M" }));
        await Payload(await super.PutAsJsonAsync($"/api/mentorship/people/{pm}", new { kind = "pm", name = "Futuro Misionero", email = pmEmail, gender = "M", mentorId = mentor }));
        return (mentor, mentorEmail, pm, pmEmail);
    }

    private static JsonNode? Provider(JsonNode view, string email) =>
        view["providers"]!.AsArray().FirstOrDefault(p => (string?)p!["email"] == email);

    [DbFact]
    public async Task SignUp_WaitsForTheBishopric_ThenThePmPicks_TheDoctorUploads_AndTheClerkRetrieves()
    {
        var g = await Group();
        var super = api.ClientFor(api.SuperAdminEmail);
        var clerk = api.ClientFor(api.AdminEmail);
        var pm = api.ClientFor(g.PmEmail);
        var mentor = api.ClientFor(g.MentorEmail);
        var doctorEmail = api.TrackProviderEmail(NewEmail("md"));
        var doctor = api.ClientFor(doctorEmail);

        // The public sign-up page: a doctor with two practices.
        var signup = new
        {
            kind = "doctor", name = "Dra. Ana Prueba", credentials = "MD", licenseNumber = "123", licenseState = "UT", email = doctorEmail,
            languages = "Español, English",
            practices = new[] { new { name = "Clínica Norte", street = "1 N Main St", city = "Orem", state = "UT" }, new { name = "Clínica Sur", street = "2 S State St", city = "Provo", state = "UT" } },
        };
        Assert.True((bool)(await Payload(await api.PublicClient().PostAsJsonAsync("/api/public/proveedores", signup)))!);
        // Signing up again with the same email changes nothing and says the same.
        Assert.True((bool)(await Payload(await api.PublicClient().PostAsJsonAsync("/api/public/proveedores", signup with { }))));
        // Without a practice address it is refused; without the public key it does not exist.
        Assert.Equal(HttpStatusCode.BadRequest, (await api.PublicClient().PostAsJsonAsync("/api/public/proveedores",
            new { kind = "doctor", name = "X", email = api.TrackProviderEmail(NewEmail("x")) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.PublicClient(key: false).PostAsJsonAsync("/api/public/proveedores", signup)).StatusCode);

        // Pending: the bishopric sees it; the PM does not; the doctor sees only their own sign-up.
        var staffView = await Payload(await super.GetAsync("/api/mission-papers"));
        var pending = Provider(staffView, doctorEmail)!;
        Assert.Equal("pending", (string?)pending["status"]);
        Assert.Equal(2, pending["practices"]!.AsArray().Count);
        var id = (string)pending["id"]!;
        api.Track(id);
        Assert.DoesNotContain((await Payload(await pm.GetAsync("/api/mission-papers")))["providers"]!.AsArray(), p => (string?)p!["id"] == id);
        var waiting = await Payload(await doctor.GetAsync("/api/mission-papers"));
        Assert.Equal("none", (string?)waiting["me"]!["role"]);
        Assert.Equal("pending", (string?)waiting["providers"]![0]!["status"]);
        Assert.Empty(waiting["people"]!.AsArray());
        // Picking a provider who is not approved is refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await pm.PutAsJsonAsync($"/api/mission-papers/people/{g.Pm}", new { doctorId = id })).StatusCode);

        // Only the bishopric approves (a clerk can not).
        Assert.Equal(HttpStatusCode.Forbidden, (await clerk.PostAsJsonAsync($"/api/mission-papers/providers/{id}/decision", new { approve = true })).StatusCode);
        Assert.Equal("disabled", (string?)await Payload(await super.PostAsJsonAsync($"/api/mission-papers/providers/{id}/decision", new { approve = true })));

        // The doctor is never a Member of the bishopric tool: no ward directory, even with Access:RequireListed off.
        Assert.Equal(HttpStatusCode.Forbidden, (await doctor.GetAsync("/api/members")).StatusCode);

        // The PM sees them without the private details, and picks the second practice.
        var pmView = await Payload(await pm.GetAsync("/api/mission-papers"));
        var seen = pmView["providers"]!.AsArray().Single(p => (string?)p!["id"] == id)!;
        Assert.Null(seen["email"]);
        Assert.Null(seen["licenseNumber"]);
        var practice = (string)seen["practices"]![1]!["id"]!;
        var saved = await Payload(await pm.PutAsJsonAsync($"/api/mission-papers/people/{g.Pm}", new
        {
            doctorId = id, doctorPracticeId = practice,
            steps = new Dictionary<string, object> { ["portal"] = new { on = "2026-12-20", note = "Cuenta creada" }, ["call"] = new { on = "", note = "" } },
        }));
        Assert.Equal(practice, (string?)saved["doctorPracticeId"]);
        Assert.Equal("2026-12-20", (string?)saved["steps"]!["portal"]!["on"]);
        Assert.Null(saved["steps"]!["call"]);
        Assert.Equal(HttpStatusCode.BadRequest, (await pm.PutAsJsonAsync($"/api/mission-papers/people/{g.Pm}",
            new { steps = new Dictionary<string, object> { ["worthiness"] = new { on = "2026-12-20" } } })).StatusCode);

        // The doctor now sees the PM (and only that), and uploads the physical; not the dental.
        var docView = await Payload(await doctor.GetAsync("/api/mission-papers"));
        Assert.Equal("provider", (string?)docView["me"]!["role"]);
        var mine = docView["people"]!.AsArray().Single()!;
        Assert.Equal(g.Pm, (string?)mine["id"]);
        Assert.Equal(["physical", "invoice"], mine["canUpload"]!.AsArray().Select(x => (string)x!));
        Assert.Empty(mine["steps"]!.AsObject());
        Assert.Equal(HttpStatusCode.Forbidden, (await doctor.PostAsync($"/api/mission-papers/people/{g.Pm}/forms?kind=dental&name=x.pdf", Pdf())).StatusCode);
        // Only PDF, JPEG or PNG.
        var text = new StringContent("not a pdf");
        text.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        Assert.Equal(HttpStatusCode.BadRequest, (await doctor.PostAsync($"/api/mission-papers/people/{g.Pm}/forms?kind=physical", text)).StatusCode);
        var form = await Payload(await doctor.PostAsync($"/api/mission-papers/people/{g.Pm}/forms?kind=physical&name=../../examen.pdf", Pdf()));
        var formId = (string)form["id"]!;
        Assert.Equal("examen.pdf", (string?)form["fileName"]);

        // The physical step is dated; the mentor sees that it arrived but can not open it.
        var mentorView = await Payload(await mentor.GetAsync("/api/mission-papers"));
        var onMentor = mentorView["people"]!.AsArray().Single(p => (string?)p!["id"] == g.Pm)!;
        Assert.NotNull(onMentor["steps"]!["physical"]!["on"]);
        var f = onMentor["forms"]!.AsArray().Single()!;
        Assert.False((bool)f["canOpen"]!);
        Assert.Null(f["fileName"]);
        Assert.Equal(HttpStatusCode.NotFound, (await mentor.GetAsync($"/api/mission-papers/forms/{formId}")).StatusCode);

        // The PM opens their own; the clerk's download marks it retrieved, and then the doctor can not remove it.
        Assert.Equal(HttpStatusCode.OK, (await pm.GetAsync($"/api/mission-papers/forms/{formId}")).StatusCode);
        var file = await clerk.GetAsync($"/api/mission-papers/forms/{formId}");
        Assert.Equal("application/pdf", file.Content.Headers.ContentType?.MediaType);
        var afterClerk = await Payload(await super.GetAsync("/api/mission-papers"));
        var retrieved = afterClerk["people"]!.AsArray().Single(p => (string?)p!["id"] == g.Pm)!["forms"]![0]!;
        Assert.NotNull((long?)retrieved["retrieved"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await doctor.DeleteAsync($"/api/mission-papers/forms/{formId}")).StatusCode);

        // The doctor's invoice: the bishopric, the clerks and the doctor see it; the PM and the mentor do not even see it
        // exists, and can not open it. It does not date a step. There is no blank invoice.
        Assert.Equal(HttpStatusCode.BadRequest, (await clerk.PostAsync("/api/mission-papers/blank-forms?kind=invoice&name=f.pdf", Pdf())).StatusCode);
        var invoice = await Payload(await doctor.PostAsync($"/api/mission-papers/people/{g.Pm}/forms?kind=invoice&name=Factura 001.pdf", Pdf("invoice")));
        var invoiceId = (string)invoice["id"]!;
        Assert.Equal("invoice", (string?)invoice["kind"]);
        Assert.Equal("Factura 001.pdf", (string?)invoice["fileName"]);
        Assert.True((bool)invoice["canOpen"]!);
        foreach (var who in new[] { pm, mentor })
        {
            var hidden = (await Payload(await who.GetAsync("/api/mission-papers")))["people"]!.AsArray().Single(p => (string?)p!["id"] == g.Pm)!;
            Assert.DoesNotContain(hidden["forms"]!.AsArray(), x => (string?)x!["kind"] == "invoice");
            Assert.Null(hidden["steps"]!["invoice"]);
            Assert.Equal(HttpStatusCode.NotFound, (await who.GetAsync($"/api/mission-papers/forms/{invoiceId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await who.DeleteAsync($"/api/mission-papers/forms/{invoiceId}")).StatusCode);
        }
        Assert.Contains((await Payload(await doctor.GetAsync("/api/mission-papers")))["people"]![0]!["forms"]!.AsArray(), x => (string?)x!["id"] == invoiceId);
        var onStaff = (await Payload(await super.GetAsync("/api/mission-papers")))["people"]!.AsArray().Single(p => (string?)p!["id"] == g.Pm)!;
        Assert.Contains(onStaff["forms"]!.AsArray(), x => (string?)x!["id"] == invoiceId && (bool)x!["canOpen"]!);
        Assert.Equal(HttpStatusCode.OK, (await clerk.GetAsync($"/api/mission-papers/forms/{invoiceId}")).StatusCode);

        // Reviews: the PM who went reviews; the mentor can not; others see it without who wrote it; the bishopric sees who.
        Assert.Equal(HttpStatusCode.BadRequest, (await pm.PutAsJsonAsync($"/api/mission-papers/providers/{id}/review", new { rating = 6 })).StatusCode);
        await Payload(await pm.PutAsJsonAsync($"/api/mission-papers/providers/{id}/review", new { rating = 5, comment = "Muy amable y habla español" }));
        Assert.Equal(HttpStatusCode.Forbidden, (await mentor.PutAsJsonAsync($"/api/mission-papers/providers/{id}/review", new { rating = 1 })).StatusCode);
        var rev = (await Payload(await mentor.GetAsync("/api/mission-papers")))["providers"]!.AsArray().Single(p => (string?)p!["id"] == id)!;
        Assert.Equal(5.0, (double)rev["rating"]!);
        Assert.Null(rev["reviews"]![0]!["author"]);
        var revStaff = Provider(await Payload(await super.GetAsync("/api/mission-papers")), doctorEmail)!;
        Assert.Equal("Futuro Misionero", (string?)revStaff["reviews"]![0]!["author"]);

        // A declined (or removed) provider is no longer anyone's pick.
        await Payload(await super.PostAsJsonAsync($"/api/mission-papers/providers/{id}/decision", new { approve = false, note = "Licencia vencida" }));
        var after = await Payload(await pm.GetAsync("/api/mission-papers"));
        Assert.Null(after["people"]!.AsArray().Single()!["doctorId"]);
    }

    [DbFact]
    public async Task BlankForms_StaffUpload_EveryoneInTheProgramDownloads()
    {
        var g = await Group();
        var clerk = api.ClientFor(api.AdminEmail);
        var pm = api.ClientFor(g.PmEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await pm.PostAsync("/api/mission-papers/blank-forms?kind=dental&name=dental.pdf", Pdf())).StatusCode);
        var blank = await Payload(await clerk.PostAsync("/api/mission-papers/blank-forms?kind=dental&name=Evaluacion dental.pdf", Pdf("blank")));
        api.Track((string)blank["id"]!);
        var view = await Payload(await pm.GetAsync("/api/mission-papers"));
        Assert.Contains(view["blanks"]!.AsArray(), b => (string?)b!["id"] == (string?)blank["id"]);
        Assert.Equal(HttpStatusCode.OK, (await pm.GetAsync($"/api/mission-papers/forms/{blank["id"]}")).StatusCode);
        // Someone outside the program gets nothing.
        Assert.Equal(HttpStatusCode.NotFound, (await api.ClientFor(NewEmail("stranger")).GetAsync($"/api/mission-papers/forms/{blank["id"]}")).StatusCode);
    }
}
