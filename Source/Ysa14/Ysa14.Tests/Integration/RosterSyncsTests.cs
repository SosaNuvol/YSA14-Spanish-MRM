using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// The roster sync history: admins only, the list's counts, and one sync's changes with the member's current name.
/// The import scripts write the history; here a sync is written straight to the database. Fake data only.
/// </summary>
public class RosterSyncsTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    /// <summary>A test member (through the API) and a sync that added them and updated their surname.</summary>
    private async Task<(string Sync, string Member)> NewSync(HttpClient admin)
    {
        var member = api.NewProxy(ProxyIds.Member);
        (await admin.PutAsJsonAsync($"/api/members/{member}", new { given = "Prueba", surname = "Sincronizada", pref = "Probi" })).EnsureSuccessStatusCode();
        var sync = api.NewProxy(ProxyIds.RosterSync);

        await using var cn = new SqlConnection(ApiFixture.ConnectionString);
        await cn.OpenAsync();
        await using var cmd = new SqlCommand("""
            DECLARE @m int = (SELECT MemberID FROM YSA.Members WHERE Proxy = @member);
            INSERT INTO YSA.RosterSyncs (Proxy, PartKey, Source, Files, RunBy, RowsInFile, Inserted, Updated, ContactsFilled, Unchanged, NotInFile)
            VALUES (@sync, @part, 'LCR', N'LCR_Test.csv', N'TEST\runner', 3, 1, 1, 1, 1, 1);
            DECLARE @s int = SCOPE_IDENTITY();
            INSERT INTO YSA.RosterSyncChanges (RosterSyncId, MemberId, ChangeType, FieldName, OldValue, NewValue)
            VALUES (@s, @m, 'added', NULL, NULL, NULL),
                   (@s, @m, 'updated', 'Surnames', N'Antes', N'Sincronizada'),
                   (@s, @m, 'filled', 'Phone', NULL, N'801-555-0100');
            """, cn);
        cmd.Parameters.AddWithValue("@member", member);
        cmd.Parameters.AddWithValue("@sync", sync);
        cmd.Parameters.AddWithValue("@part", ProxyIds.PartKeyOf(sync));
        await cmd.ExecuteNonQueryAsync();
        return (sync, member);
    }

    [DbFact]
    public async Task Members_CanNotSeeSyncs()
    {
        var member = api.ClientFor(api.MemberEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/roster-syncs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync($"/api/roster-syncs/{api.NewProxy(ProxyIds.RosterSync)}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClientFor(null).GetAsync("/api/roster-syncs")).StatusCode);
    }

    [DbFact]
    public async Task Admin_SeesTheSync_AndItsChanges()
    {
        var admin = api.ClientFor(api.AdminEmail);
        var (sync, member) = await NewSync(admin);

        var s = (await Payload(await admin.GetAsync("/api/roster-syncs"))).AsArray().Single(x => (string?)x!["id"] == sync)!;
        Assert.Equal("LCR", (string?)s["source"]);
        Assert.Equal("LCR_Test.csv", (string?)s["files"]);
        Assert.Equal(3, (int)s["rows"]!);
        Assert.Equal(1, (int)s["inserted"]!);
        Assert.Equal(1, (int)s["filled"]!);
        Assert.Null(s["changes"]);   // the list has the counts only

        var d = await Payload(await admin.GetAsync($"/api/roster-syncs/{sync}"));
        var changes = d["changes"]!.AsArray();
        Assert.Equal(3, changes.Count);
        Assert.All(changes, c =>
        {
            Assert.Equal(member, (string?)c!["memberId"]);
            Assert.Equal("Probi Sincronizada", (string?)c["name"]);   // the preferred name, as the page shows people
            Assert.True((bool)c["active"]!);
        });
        var updated = changes.Single(c => (string?)c!["kind"] == "updated")!;
        Assert.Equal("Surnames", (string?)updated["field"]);
        Assert.Equal("Antes", (string?)updated["from"]);
        Assert.Equal("Sincronizada", (string?)updated["to"]);
        Assert.Equal("801-555-0100", (string?)changes.Single(c => (string?)c!["kind"] == "filled")!["to"]);
    }

    [DbFact]
    public async Task BadOrUnknownId()
    {
        var admin = api.ClientFor(api.AdminEmail);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"/api/roster-syncs/{api.NewProxy(ProxyIds.Member)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/roster-syncs/{api.NewProxy(ProxyIds.RosterSync)}")).StatusCode);
    }
}
