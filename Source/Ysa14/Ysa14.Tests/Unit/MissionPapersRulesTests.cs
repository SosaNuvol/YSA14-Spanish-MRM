using Ysa14.Business.Facades;
using Xunit;

namespace Ysa14.Tests.Unit;

public class MissionPapersRulesTests
{
    [Fact]
    public void Steps_KeepKnownStepsWithADateOrNote()
    {
        const string json = """{"portal":{"on":"2026-12-20"},"physical":{"note":"Cita el 5"},"call":{},"worthiness":{"on":"2026-12-01"}}""";
        var steps = MissionPapersFacade.ReadSteps(json);
        Assert.Equal(["physical", "portal"], steps.Keys.Order());
        Assert.Equal("2026-12-20", steps["portal"].On);
        Assert.Empty(MissionPapersFacade.ReadSteps("not json"));
        Assert.Empty(MissionPapersFacade.ReadSteps(null));
        Assert.Contains("physical", MissionPapersFacade.Steps);
        Assert.Contains("dental", MissionPapersFacade.Steps);
    }

    [Theory]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31 }, "application/pdf")]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "image/png")]
    [InlineData(new byte[] { 0x3C, 0x68, 0x74, 0x6D, 0x6C }, null)]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38 }, null)]
    public void Forms_ArePdfJpegOrPng(byte[] head, string? type) =>
        Assert.Equal(type, MissionPapersFacade.SniffFormType(head));

    [Theory]
    [InlineData("../../examen.pdf", "physical", "application/pdf", "examen.pdf")]
    [InlineData(@"C:\Users\x\Dental Ana.PDF", "dental", "application/pdf", "Dental Ana.pdf")]
    [InlineData("foto.png", "physical", "image/jpeg", "foto.jpg")]
    [InlineData("<script>\";.pdf", "physical", "application/pdf", "script.pdf")]
    [InlineData(null, "dental", "image/png", "examen-dental.png")]
    [InlineData("   ", "physical", "application/pdf", "examen-fisico.pdf")]
    [InlineData(null, "invoice", "application/pdf", "factura.pdf")]
    public void FileNames_AreSafe(string? name, string kind, string type, string expected) =>
        Assert.Equal(expected, MissionPapersFacade.SafeFileName(name, kind, type));

    [Fact]
    public void Rating_IsTheAverageToOneDecimal()
    {
        Assert.Null(MissionPapersFacade.Average([]));
        Assert.Equal(4.7, MissionPapersFacade.Average([5, 5, 4]));
        Assert.Equal("dental", MissionPapersFacade.FormKindOf("dentist"));
        Assert.Equal("physical", MissionPapersFacade.FormKindOf("doctor"));
    }
}
