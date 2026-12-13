using Ysa14.Business.Facades;
using Xunit;

namespace Ysa14.Tests.Unit;

/// <summary>The dates a recurring calendar event falls on.</summary>
public class CalendarRecurrenceTests
{
    private static DateTime D(string s) => DateTime.Parse(s);

    [Fact]
    public void Weekly_And_Biweekly()
    {
        var weekly = CalendarFacade.Occurrences(D("2027-01-04"), "weekly", null, D("2027-02-01"));
        Assert.Equal([D("2027-01-04"), D("2027-01-11"), D("2027-01-18"), D("2027-01-25"), D("2027-02-01")], weekly);
        var biweekly = CalendarFacade.Occurrences(D("2027-01-04"), "biweekly", null, D("2027-02-01"));
        Assert.Equal([D("2027-01-04"), D("2027-01-18"), D("2027-02-01")], biweekly);
    }

    [Fact]
    public void Monthly_ThirdSaturday()
    {
        // 2027-01-16 is the third Saturday of January 2027.
        var dates = CalendarFacade.Occurrences(D("2027-01-16"), "monthly", 3, D("2027-05-31"));
        Assert.Equal([D("2027-01-16"), D("2027-02-20"), D("2027-03-20"), D("2027-04-17"), D("2027-05-15")], dates);
    }

    [Fact]
    public void Monthly_TakesTheWeekFromTheFirstDate()
    {
        // 2027-01-16 is a third Saturday, so no week is needed.
        Assert.Equal(3, CalendarFacade.WeekOfMonth(D("2027-01-16")));
        Assert.Equal(D("2027-02-20"), CalendarFacade.Occurrences(D("2027-01-16"), "monthly", null, D("2027-02-28"))[1]);
    }

    [Fact]
    public void Monthly_Last()
    {
        // 2027-01-29 is the last Friday of January (the fifth): "last" every month.
        Assert.Equal(5, CalendarFacade.WeekOfMonth(D("2027-01-29")));
        var dates = CalendarFacade.Occurrences(D("2027-01-29"), "monthly", null, D("2027-03-31"));
        Assert.Equal([D("2027-01-29"), D("2027-02-26"), D("2027-03-26")], dates);
    }

    [Fact]
    public void Monthly_StartsOnTheNextMatchingDay()
    {
        // Asked for the first Tuesday starting 2027-01-10: January's first Tuesday (the 5th) has passed.
        var dates = CalendarFacade.Occurrences(D("2027-01-12"), "monthly", 1, D("2027-03-31"));
        Assert.Equal([D("2027-02-02"), D("2027-03-02")], dates);
    }
}
