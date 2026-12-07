using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>Talk topics: admins only, round trips, assigning one to a talk, and deleting it. Fake data only.</summary>
public class TalkTopicsTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private async Task<string> NewTopic(HttpClient admin, object body)
    {
        var id = api.NewProxy(ProxyIds.TalkTopic);
        (await admin.PutAsJsonAsync($"/api/topics/{id}", body)).EnsureSuccessStatusCode();
        return id;
    }

    [DbFact]
    public async Task Members_CanNotSeeTopics()
    {
        var member = api.ClientFor(api.MemberEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/topics")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsJsonAsync($"/api/topics/{api.NewProxy(ProxyIds.TalkTopic)}",
            new { title = "La fe" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/topics")).StatusCode);
    }

    [DbFact]
    public async Task Admin_RoundTrip_KeepsLinesAndLinks()
    {
        var admin = api.ClientFor(api.AdminEmail);
        const string description = "Lee Alma 32.\nhttps://www.churchofjesuschrist.org/study/scriptures/bofm/alma/32?lang=spa&id=p21#p21\n<b>no es HTML</b>";
        var topic = await NewTopic(admin, new { title = "  La fe en Jesucristo  ", description });

        var t = (await Payload(await admin.GetAsync("/api/topics"))).AsArray().Single(x => (string?)x!["id"] == topic)!;
        Assert.Equal("La fe en Jesucristo", (string?)t["title"]);
        Assert.Equal(description, (string?)t["description"]);   // stored as typed: the page escapes it when shown

        (await admin.PutAsJsonAsync($"/api/topics/{topic}", new { title = "La fe", description = (string?)null })).EnsureSuccessStatusCode();
        t = (await Payload(await admin.GetAsync("/api/topics"))).AsArray().Single(x => (string?)x!["id"] == topic)!;
        Assert.Equal("La fe", (string?)t["title"]);
        Assert.Null(t["description"]);
    }

    [DbFact]
    public async Task Talk_GetsTopic_AndKeepsTitleAfterDelete()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var topic = await NewTopic(admin, new { title = "El día de reposo", description = "https://example.org/reposo" });
        var talk = api.NewProxy(ProxyIds.Talk);
        (await admin.PutAsJsonAsync($"/api/talks/{talk}", new { name = "Orador de prueba", date = "2026-12-13", kind = "talk", topicId = topic })).EnsureSuccessStatusCode();

        var t = (await Payload(await admin.GetAsync("/api/talks"))).AsArray().Single(x => (string?)x!["id"] == talk)!;
        Assert.Equal(topic, (string?)t["topicId"]);
        Assert.Equal("El día de reposo", (string?)t["topic"]);   // the title is copied when no topic is typed

        (await admin.DeleteAsync($"/api/topics/{topic}")).EnsureSuccessStatusCode();
        Assert.DoesNotContain((await Payload(await admin.GetAsync("/api/topics"))).AsArray(), x => (string?)x!["id"] == topic);
        t = (await Payload(await admin.GetAsync("/api/talks"))).AsArray().Single(x => (string?)x!["id"] == talk)!;
        Assert.Null(t["topicId"]);
        Assert.Equal("El día de reposo", (string?)t["topic"]);

        // A deleted topic can not be assigned again.
        var r = await admin.PutAsJsonAsync($"/api/talks/{talk}", new { name = "Orador de prueba", date = "2026-12-13", kind = "talk", topicId = topic });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True(JsonNode.Parse(await r.Content.ReadAsStringAsync())!["validationErrors"]!.AsObject().ContainsKey("topicId"));
    }

    [DbFact]
    public async Task Validation()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var r = await admin.PutAsJsonAsync($"/api/topics/{api.NewProxy(ProxyIds.TalkTopic)}", new { title = " ", description = new string('x', 4001) });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var errors = JsonNode.Parse(await r.Content.ReadAsStringAsync())!["validationErrors"]!.AsObject();
        foreach (var f in new[] { "title", "description" }) Assert.True(errors.ContainsKey(f), f);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/topics/{api.NewProxy(ProxyIds.Talk)}",
            new { title = "x" })).StatusCode);
    }
}
