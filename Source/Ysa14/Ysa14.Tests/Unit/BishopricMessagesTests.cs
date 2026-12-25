using Ysa14.Business.Facades;
using Xunit;

namespace Ysa14.Tests.Unit;

public class BishopricMessagePhoneTests
{
    [Theory]
    [InlineData("+1 (801) 555-0123", "+18015550123")]
    [InlineData("801-555-0123", "8015550123")]
    [InlineData(" +52 55 1234 5678 ", "+525512345678")]
    [InlineData("555-01", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Phone_KeepsDigitsAndPlus(string? raw, string? expected) =>
        Assert.Equal(expected, BishopricMessagesFacade.Phone(raw));
}
