using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>Bishopric messages: only the bishopric writes; the ward reads what is published; the public link. Fake data only.</summary>
public class BishopricMessagesTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private async Task<JsonNode?> Find(HttpClient c, string id) =>
        (await Payload(await c.GetAsync("/api/bishopric-messages"))).AsArray().SingleOrDefault(x => (string?)x!["id"] == id);

    private async Task<string> NewMessage(HttpClient bishopric, object body)
    {
        var id = api.NewProxy(ProxyIds.BishopricMessage);
        (await bishopric.PutAsJsonAsync($"/api/bishopric-messages/{id}", body)).EnsureSuccessStatusCode();
        return id;
    }

    [DbFact]
    public async Task OnlyTheBishopric_Writes()
    {
        foreach (var email in new[] { api.AdminEmail, api.MemberEmail })
        {
            var c = api.ClientFor(email);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.PutAsJsonAsync($"/api/bishopric-messages/{api.NewProxy(ProxyIds.BishopricMessage)}",
                new { title = "Hola", body = "x" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/bishopric-messages/recipients")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/bishopric-messages")).StatusCode);
    }

    [DbFact]
    public async Task Drafts_AreTheBishoprics_PublishedAreForEveryone()
    {
        var bishopric = api.ClientFor(api.SuperAdminEmail);
        var member = api.ClientFor(api.MemberEmail);
        const string body = "# Feliz Navidad 🎄\n\n**Cristo** vive.\n<b>no es HTML</b>";
        var id = await NewMessage(bishopric, new { title = "  Mensaje de Navidad  ", body });

        var m = (await Find(bishopric, id))!;
        Assert.Equal("Mensaje de Navidad", (string?)m["title"]);
        Assert.Equal(body, (string?)m["body"]);   // stored as typed: the page escapes it when shown
        Assert.Equal("draft", (string?)m["status"]);
        Assert.Null(m["shareKey"]);
        Assert.Null(await Find(member, id));

        (await bishopric.PutAsJsonAsync($"/api/bishopric-messages/{id}", new { title = "Mensaje de Navidad", body, status = "published" })).EnsureSuccessStatusCode();
        m = (await Find(member, id))!;
        Assert.Equal("published", (string?)m["status"]);
        Assert.NotNull(m["published"]);
        Assert.NotNull(m["shareKey"]);
        Assert.Null(m["publishedBy"]);   // members do not see who published it or how it was sent
        Assert.Null(m["sentVia"]);
    }

    [DbFact]
    public async Task Sent_PublishesAndRecordsTheChannels()
    {
        var bishopric = api.ClientFor(api.SuperAdminEmail);
        var id = await NewMessage(bishopric, new { title = "Mensaje de Pascua", body = "Él vive." });

        var r = await Payload(await bishopric.PostAsJsonAsync($"/api/bishopric-messages/{id}/sent", new { via = "whatsapp" }));
        Assert.Equal("published", (string?)r["status"]);
        r = await Payload(await bishopric.PostAsJsonAsync($"/api/bishopric-messages/{id}/sent", new { via = "email" }));
        Assert.Equal("whatsapp,email", (string?)r["sentVia"]);
        Assert.NotNull(r["sent"]);

        var bad = await bishopric.PostAsJsonAsync($"/api/bishopric-messages/{id}/sent", new { via = "fax" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [DbFact]
    public async Task PublicLink_ShowsOnlyPublished_AndNewLinkTurnsTheOldOneOff()
    {
        var bishopric = api.ClientFor(api.SuperAdminEmail);
        var id = await NewMessage(bishopric, new { title = "Un pensamiento", body = "Ama a tu prójimo.", signature = "Obispo Prueba", status = "published" });
        var key = (string)(await Find(bishopric, id))!["shareKey"]!;

        var visitor = api.PublicClient();
        var p = await Payload(await visitor.GetAsync($"/api/public/mensajes/{key}"));
        Assert.Equal("Un pensamiento", (string?)p["title"]);
        Assert.Equal("Obispo Prueba", (string?)p["signature"]);
        Assert.Null(p["id"]);

        Assert.Equal(HttpStatusCode.NotFound, (await api.PublicClient(key: false).GetAsync($"/api/public/mensajes/{key}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/public/mensajes/{Guid.NewGuid()}")).StatusCode);

        var newKey = (string)(await Payload(await bishopric.PostAsync($"/api/bishopric-messages/{id}/new-link", null)))["shareKey"]!;
        Assert.NotEqual(key, newKey);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/public/mensajes/{key}")).StatusCode);
        (await visitor.GetAsync($"/api/public/mensajes/{newKey}")).EnsureSuccessStatusCode();

        // Back to draft, or deleted: the link stops working.
        (await bishopric.PutAsJsonAsync($"/api/bishopric-messages/{id}", new { title = "Un pensamiento", body = "Ama a tu prójimo.", status = "draft" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/api/public/mensajes/{newKey}")).StatusCode);
        (await bishopric.DeleteAsync($"/api/bishopric-messages/{id}")).EnsureSuccessStatusCode();
        Assert.Null(await Find(bishopric, id));
    }

    [DbFact]
    public async Task EnglishVersion_IsOptionalButWhole()
    {
        var bishopric = api.ClientFor(api.SuperAdminEmail);
        var id = await NewMessage(bishopric, new
        {
            title = "¿Hay lugar en el mesón?", body = "## Un regalo\nTexto", titleEn = " Is There Room in the Inn? ", bodyEn = "## A Gift\nText", status = "published",
        });
        var m = (await Find(api.ClientFor(api.MemberEmail), id))!;
        Assert.Equal("Is There Room in the Inn?", (string?)m["titleEn"]);
        Assert.Equal("## A Gift\nText", (string?)m["bodyEn"]);

        var p = await Payload(await api.PublicClient().GetAsync($"/api/public/mensajes/{(string)m["shareKey"]!}"));
        Assert.Equal("¿Hay lugar en el mesón?", (string?)p["title"]);
        Assert.Equal("Is There Room in the Inn?", (string?)p["titleEn"]);

        // Spanish only again: both English fields cleared.
        (await bishopric.PutAsJsonAsync($"/api/bishopric-messages/{id}", new { title = "¿Hay lugar en el mesón?", body = "Texto", status = "published" })).EnsureSuccessStatusCode();
        m = (await Find(bishopric, id))!;
        Assert.Null(m["titleEn"]);
        Assert.Null(m["bodyEn"]);

        // Half an English version is refused.
        var r = await bishopric.PutAsJsonAsync($"/api/bishopric-messages/{id}", new { title = "x", body = "y", titleEn = "Only a title" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True(JsonNode.Parse(await r.Content.ReadAsStringAsync())!["validationErrors"]!.AsObject().ContainsKey("bodyEn"));
    }

    [DbFact]
    public async Task Validation()
    {
        var bishopric = api.ClientFor(api.SuperAdminEmail);
        var r = await bishopric.PutAsJsonAsync($"/api/bishopric-messages/{api.NewProxy(ProxyIds.BishopricMessage)}",
            new { title = " ", body = new string('x', 20001), status = "secret" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var errors = JsonNode.Parse(await r.Content.ReadAsStringAsync())!["validationErrors"]!.AsObject();
        foreach (var f in new[] { "title", "body", "status" }) Assert.True(errors.ContainsKey(f), f);
        Assert.Equal(HttpStatusCode.BadRequest, (await bishopric.PutAsJsonAsync($"/api/bishopric-messages/{api.NewProxy(ProxyIds.Talk)}",
            new { title = "x", body = "x" })).StatusCode);
    }
}
