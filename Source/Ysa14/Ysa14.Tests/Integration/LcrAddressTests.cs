using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using Ysa14.Business.Helpers;
using Ysa14.Tests.Support;
using Xunit;

namespace Ysa14.Tests.Integration;

/// <summary>
/// The member's current address lives on the member; LCR's is kept apart (Import-LcrReports.ps1 fills it) so the
/// bishopric and the secretaries can see who differs, update LCR and mark it, and see when and how each address was
/// confirmed. Leaders and Members never get LCR's address or the confirmations.
/// </summary>
public class LcrAddressTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<JsonNode> Payload(HttpResponseMessage r)
    {
        var body = await r.Content.ReadAsStringAsync();
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {body}");
        return JsonNode.Parse(body)!["payload"]!;
    }

    private static JsonNode Row(JsonNode list, string id) => list.AsArray().Single(x => (string?)x!["id"] == id)!;

    /// <summary>What an LCR import does: LCR's address on the member, apart from the current one.</summary>
    private static void SetLcrAddress(string proxy, string street1, string city)
    {
        using var cn = new SqlConnection(ApiFixture.ConnectionString);
        cn.Open();
        using var cmd = new SqlCommand(@"UPDATE YSA.Members SET LcrAddressStreet1 = @s, LcrAddressStreet2 = NULL, LcrAddressCity = @c,
            LcrAddressState = N'UT', LcrAddressPostalCode = NULL, LcrAddressCountry = NULL, LcrAddressDate = SYSDATETIMEOFFSET()
            WHERE Proxy = @p", cn);
        cmd.Parameters.AddWithValue("@s", street1);
        cmd.Parameters.AddWithValue("@c", city);
        cmd.Parameters.AddWithValue("@p", proxy);
        Assert.Equal(1, cmd.ExecuteNonQuery());
    }

    [DbFact]
    public async Task AddressVsLcr_ConfirmAndMarkUpdated()
    {
        var super = api.ClientFor(api.SuperAdminEmail);
        var admin = api.ClientFor(api.AdminEmail);
        await Payload(await super.PutAsJsonAsync("/api/app-users", new { email = api.ManagedEmail, displayName = "Test Leader", role = "Leader", active = true }));
        var leader = api.ClientFor(api.ManagedEmail);
        var member = api.ClientFor(api.MemberEmail);

        var id = api.NewProxy(ProxyIds.Member);
        (await admin.PutAsJsonAsync($"/api/members/{id}", new
        {
            given = "Direccion", surname = "Prueba", address = new { street1 = "45 North Center Street", city = "Orem", state = "UT" },
        })).EnsureSuccessStatusCode();

        // Typed in Miembros: confirmed now, by the secretary, "staff". LCR's address is not known yet: no difference.
        var row = Row(await Payload(await admin.GetAsync("/api/members")), id);
        Assert.Equal("staff", (string?)row["addressConfirmedHow"]);
        Assert.Equal(api.AdminEmail, (string?)row["addressConfirmedBy"]);
        Assert.NotNull(row["addressConfirmed"]);
        Assert.Null(row["lcrAddressDate"]);
        Assert.Null(row["addressDiffers"]);

        // LCR has the same address written another way: not a difference.
        SetLcrAddress(id, "45 N Center St.", "OREM");
        row = Row(await Payload(await admin.GetAsync("/api/members")), id);
        Assert.Equal("45 N Center St.", (string?)row["lcrAddress"]!["street1"]);
        Assert.Null(row["addressDiffers"]);

        // LCR has an old address: it differs, for the bishopric and the secretaries only.
        SetLcrAddress(id, "9 Old Road", "Provo");
        foreach (var staff in new[] { admin, super })
            Assert.True((bool?)Row(await Payload(await staff.GetAsync("/api/members")), id)["addressDiffers"]);
        row = Row(await Payload(await leader.GetAsync("/api/members")), id);
        Assert.Equal("45 North Center Street", (string?)row["address"]!["street1"]);
        Assert.Null(row["lcrAddress"]);
        Assert.Null(row["addressDiffers"]);
        Assert.Null(row["addressConfirmedBy"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PostAsJsonAsync($"/api/members/{id}/lcr-updated", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await leader.PostAsJsonAsync($"/api/members/{id}/address-confirmed", new { how = "staff" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync($"/api/members/{id}/lcr-updated", new { })).StatusCode);

        // The member said on /cita it has not changed: one tap confirms it, "cita-same".
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync($"/api/members/{id}/address-confirmed", new { how = "lcr" })).StatusCode);
        var check = await Payload(await admin.PostAsJsonAsync($"/api/members/{id}/address-confirmed", new { how = "cita-same" }));
        Assert.Equal("cita-same", (string?)check["addressConfirmedHow"]);
        Assert.True((bool?)check["addressDiffers"]);

        // Updated in LCR: LCR's address is now the current one, and the member leaves the list.
        check = await Payload(await admin.PostAsJsonAsync($"/api/members/{id}/lcr-updated", new { }));
        Assert.Null(check["addressDiffers"]);
        Assert.Equal("45 North Center Street", (string?)check["lcrAddress"]!["street1"]);
        Assert.Equal(api.AdminEmail, (string?)check["lcrUpdatedBy"]);
        row = Row(await Payload(await admin.GetAsync("/api/members")), id);
        Assert.Null(row["addressDiffers"]);
        Assert.NotNull(row["lcrUpdated"]);

        // A new address from /cita, put in Miembros by a secretary: "cita", and it differs from LCR again.
        (await admin.PutAsJsonAsync($"/api/members/{id}", new
        {
            given = "Direccion", surname = "Prueba", address = new { street1 = "700 E 800 S", city = "Orem", state = "UT" }, addressConfirmedHow = "cita",
        })).EnsureSuccessStatusCode();
        row = Row(await Payload(await admin.GetAsync("/api/members")), id);
        Assert.Equal("cita", (string?)row["addressConfirmedHow"]);
        Assert.True((bool?)row["addressDiffers"]);

        // Saving the member again without changing the address keeps how it was confirmed.
        (await admin.PutAsJsonAsync($"/api/members/{id}", new
        {
            given = "Direccion", surname = "Prueba", notes = "x", address = new { street1 = "700 E 800 S", city = "Orem", state = "UT" },
        })).EnsureSuccessStatusCode();
        Assert.Equal("cita", (string?)Row(await Payload(await admin.GetAsync("/api/members")), id)["addressConfirmedHow"]);
    }
}
