using Ysa14.Business.Facades;
using Xunit;

namespace Ysa14.Tests.Unit;

/// <summary>The mentorship program's small rules: genders as the roster writes them, and which links a post may carry.</summary>
public class MentorshipRulesTests
{
    [Theory]
    [InlineData("M", "M")]
    [InlineData("Masculino", "M")]
    [InlineData("hombre", "M")]
    [InlineData("Male", "M")]
    [InlineData("Hermano", "M")]
    [InlineData("F", "F")]
    [InlineData("Femenino", "F")]
    [InlineData("Mujer", "F")]
    [InlineData("Female", "F")]
    [InlineData("Hermana", "F")]
    [InlineData("hna", "F")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("x", null)]
    public void Gender(string? value, string? expected) => Assert.Equal(expected, MentorshipFacade.NormalizeGender(value));

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abc", true)]
    [InlineData("https://www.churchofjesuschrist.org/study/scriptures/bofm/alma/26?lang=spa", true)]
    [InlineData("http://example.com", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("youtube.com/watch", false)]
    public void Links(string url, bool ok) => Assert.Equal(ok, MentorshipFacade.IsHttpsLink(url));

    [Fact]
    public void PlanProgress_KeepsKnownItems_AndLeavesPrivateOnesOutWhenAsked()
    {
        const string json = """{"scriptures":{"status":"working","note":"5 min"},"anxiety":{"status":"help"},"worthiness":{"status":"good"}}""";
        var all = MentorshipFacade.ReadProgress(json, withPrivate: true);
        Assert.Equal(["anxiety", "scriptures"], all.Keys.Order());
        Assert.Equal("5 min", all["scriptures"].Note);
        Assert.Equal(["scriptures"], MentorshipFacade.ReadProgress(json, withPrivate: false).Keys);
        Assert.Empty(MentorshipFacade.ReadProgress("not json", withPrivate: true));
        Assert.Empty(MentorshipFacade.ReadProgress(null, withPrivate: true));
    }

    [Fact]
    public void PlanItems_FollowThePaperForm_WithoutWorthiness()
    {
        Assert.Equal(14, MentorshipFacade.PlanItems.Length);
        Assert.DoesNotContain("worthiness", MentorshipFacade.PlanItems);
        Assert.All(MentorshipFacade.PrivatePlanItems, i => Assert.Contains(i, MentorshipFacade.PlanItems));
    }
}
