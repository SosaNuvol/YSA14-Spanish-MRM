using Ysa14.Business.Facades;
using Ysa14.Business.Helpers;
using Xunit;

namespace Ysa14.Tests.Unit;

public class ProxyIdsTests
{
    [Fact]
    public void New_IsValidForItsPrefixOnly()
    {
        var p = ProxyIds.New(ProxyIds.Member);
        Assert.True(ProxyIds.IsValid(p, ProxyIds.Member));
        Assert.False(ProxyIds.IsValid(p, ProxyIds.Calling));
        Assert.Matches(@"^YSME:P\d{3}:[0-9a-f-]{36}$", p);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("YSME:P12:3f2a5c1e-0000-4000-8000-000000000000")]
    [InlineData("YSME:P123:not-a-guid")]
    [InlineData("YSME:P123:3f2a5c1e-0000-4000-8000-000000000000:extra")]
    [InlineData("ysme:P123:3f2a5c1e-0000-4000-8000-000000000000")]
    [InlineData("YSME:P123:3f2a5c1e-0000-4000-8000-000000000000'--")]
    public void IsValid_RejectsMalformed(string? proxy) => Assert.False(ProxyIds.IsValid(proxy, ProxyIds.Member));

    [Fact]
    public void PartKey_MatchesSolastaFormula()
    {
        var g = Guid.Parse("00000001-0000-0000-0000-000000000000");
        Assert.Equal("P001", ProxyIds.PartKeyFor(g));
        Assert.Equal("P123", ProxyIds.PartKeyOf("YSCA:P123:3f2a5c1e-0000-4000-8000-000000000000"));
    }
}

public class PhonesTests
{
    [Theory]
    [InlineData("(801) 555-1234", "+18015551234")]
    [InlineData("801.555.1234", "+18015551234")]
    [InlineData("1-801-555-1234", "+18015551234")]
    [InlineData("+52 55 1234 5678", "+525512345678")]
    [InlineData("0052 55 1234 5678", "+525512345678")]
    [InlineData("801-555-1234 x12", "+18015551234")]
    [InlineData("801 555 1234 (cell)", "+18015551234")]
    [InlineData("555-1234", null)]
    [InlineData("call me", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ToE164(string? typed, string? expected) => Assert.Equal(expected, Phones.ToE164(typed));
}

public class AgeTests
{
    [Theory]
    [InlineData("2004-11-30", "2026-11-30", 22)]
    [InlineData("2004-12-01", "2026-11-30", 21)]
    [InlineData("2004-02-29", "2026-02-28", 21)]
    [InlineData("2004-02-29", "2026-03-01", 22)]
    public void AgeOn(string born, string today, int expected) =>
        Assert.Equal(expected, MembersFacade.AgeOn(DateTime.Parse(born), DateTime.Parse(today)));
}

public class PhotoSniffTests
{
    [Fact]
    public void Sniff_RecognizesImagesAndRejectsOthers()
    {
        Assert.Equal("image/jpeg", PhotosFacade.SniffImageType([0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.Equal("image/png", PhotosFacade.SniffImageType([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0]));
        Assert.Equal("image/gif", PhotosFacade.SniffImageType("GIF89a.."u8.ToArray()));
        Assert.Equal("image/webp", PhotosFacade.SniffImageType("RIFF\0\0\0\0WEBPVP8 "u8.ToArray()));
        Assert.Null(PhotosFacade.SniffImageType("<html><script>"u8.ToArray()));
        Assert.Null(PhotosFacade.SniffImageType([]));
    }
}

public class MemberPhotoRolesTests
{
    [Theory]
    [InlineData("SuperAdmin", true)]
    [InlineData("Admin", true)]
    [InlineData("Leader", false)]
    [InlineData("Member", false)]
    [InlineData("None", false)]
    public void OnlyBishopricAndSecretaries(string role, bool can) =>
        Assert.Equal(can, ((Ysa14.Business.Security.ICurrentUser)new Ysa14.Business.Security.StaticCurrentUser("a@example.test", role, null)).CanManageMemberPhotos);
}

public class AddressCompareTests
{
    private static Ysa14.Business.Models.AddressDoc A(string? s1, string? city, string? state = "UT", string? zip = null, string? s2 = null, string? country = null) =>
        new() { Street1 = s1, Street2 = s2, City = city, State = state, PostalCode = zip, Country = country };

    [Fact]
    public void SameAddressWrittenAnotherWay()
    {
        Assert.True(Addresses.Same(A("123 North Main Street", "Orem", "Utah", "84057"), A("123 N. Main St", "OREM", "UT", "84057-1234")));
        Assert.True(Addresses.Same(A("45 E 300 S", "Orem", s2: "Apt #4"), A("45 East 300 South", "Orem", s2: "Apartment 4")));
        Assert.True(Addresses.Same(A("1 Elm Ave", "Provo", country: "United States"), A("1 Elm Avenue", "Provo")));
        Assert.True(Addresses.Same(A("10 Peña Cir", "Orem"), A("10 pena circle", "orem")));
        Assert.True(Addresses.Same(null, A(null, null, null)));
    }

    [Fact]
    public void DifferentAddresses()
    {
        Assert.False(Addresses.Same(A("123 N Main St", "Orem"), A("125 N Main St", "Orem")));
        Assert.False(Addresses.Same(A("123 N Main St", "Orem"), A("123 N Main St", "Provo")));
        Assert.False(Addresses.Same(A("123 N Main St", "Orem", zip: "84057"), A("123 N Main St", "Orem", zip: "84058")));
        Assert.False(Addresses.Same(A("1 Elm Ave", "Provo", s2: "Apt 2"), A("1 Elm Ave", "Provo", s2: "Apt 3")));
        Assert.False(Addresses.Same(A("123 N Main St", "Orem"), null));
    }

    [Fact]
    public void OneLine() =>
        Assert.Equal("1 Elm Ave, Apt 2, Provo, UT 84604", Addresses.Line(A("1 Elm Ave", "Provo", zip: "84604", s2: "Apt 2")));
}
