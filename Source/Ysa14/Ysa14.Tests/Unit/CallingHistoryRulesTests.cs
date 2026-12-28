using Ysa14.Business.Facades;
using Xunit;

namespace Ysa14.Tests.Unit;

/// <summary>Which history rows a calling save writes (YSA.CallingHistory).</summary>
public class CallingHistoryRulesTests
{
    private static CallingState S(string stage, bool flag = false, bool done = false, bool released = false) => new(stage, flag, done, released);

    [Fact]
    public void NewCard_IsCreated_WithItsStage()
    {
        var e = CallingHistoryRules.Events(null, S("proposed"));
        Assert.Equal([("created", (string?)null, (string?)"proposed")], e);
    }

    [Fact]
    public void NewCard_AlreadyFlaggedAndDone_RecordsEach()
    {
        var e = CallingHistoryRules.Events(null, S("setapart", flag: true, done: true));
        Assert.Equal(["created", "flagged", "completed"], e.Select(x => x.Action));
    }

    [Fact]
    public void NoChange_WritesNothing()
    {
        Assert.Empty(CallingHistoryRules.Events(S("approved", flag: true), S("approved", flag: true)));
    }

    [Fact]
    public void StageChange_KeepsFromAndTo()
    {
        var e = Assert.Single(CallingHistoryRules.Events(S("approved"), S("noreply")));
        Assert.Equal(("stage", (string?)"approved", (string?)"noreply"), e);
    }

    [Fact]
    public void Flag_AndUnflag()
    {
        Assert.Equal("flagged", Assert.Single(CallingHistoryRules.Events(S("extended"), S("extended", flag: true))).Action);
        Assert.Equal("unflagged", Assert.Single(CallingHistoryRules.Events(S("extended", flag: true), S("extended"))).Action);
    }

    [Fact]
    public void CompleteReopenAndRelease()
    {
        Assert.Equal("completed", Assert.Single(CallingHistoryRules.Events(S("setapart"), S("setapart", done: true))).Action);
        Assert.Equal("reopened", Assert.Single(CallingHistoryRules.Events(S("setapart", done: true), S("setapart"))).Action);
        Assert.Equal("released", Assert.Single(CallingHistoryRules.Events(S("setapart", done: true), S("setapart", done: true, released: true))).Action);
    }
}
