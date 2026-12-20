namespace Tcms.Reporting.UnitTests;

/// <summary>What every report shares: the text its numbers are written as, its tables and its header's lines.</summary>
[TestFixture]
public sealed class ReportModelTests
{
    [TestCase(1, 3, "33.3%")]
    [TestCase(1, 16, "6.3%")]
    [TestCase(2, 2, "100.0%")]
    [TestCase(0, 5, "0.0%")]
    [TestCase(0, 0, "—")]
    public void Should_WriteAShareToOneDecimal_When_Formatted(long part, long whole, string text) =>
        Assert.That(ReportFigures.Share(part, whole), Is.EqualTo(text));

    [Test]
    public void Should_RefuseTheTable_When_ARowIsNotAsWideAsItsColumns() =>
        Assert.That(
            () => new ReportModel.Table(["Status", "Executions"], [["PASSED"]]),
            Throws.ArgumentException.With.Message.Contains("2 columns"));

    [Test]
    public void Should_PrintEveryHeaderLineButTheSelection_When_ListingThem()
    {
        var header = new ReportHeader("type", "description", "company", "project", "note", "who", "when", "freshness", []);

        Assert.That(
            header.Entries().Select(entry => entry.Value),
            Is.EqualTo(new[] { "description", "type", "company", "project", "note", "who", "when", "freshness" }));
    }

    [TestCase(DataFreshness.Live, "Live — computed directly from this project's records as at 2026-08-04 14:03:22 UTC.")]
    [TestCase(
        DataFreshness.Projected,
        "As of 2026-08-04 14:03:22 UTC — computed from the execution fact projection, which was refreshed at that instant, "
        + "immediately before this report was produced.")]
    [TestCase(null, "Unknown — this report type is no longer installed on this server.")]
    public void Should_SayWhereTheNumbersCameFrom_When_TheHeaderIsBuilt(DataFreshness? freshness, string sentence)
    {
        var watermark = new DateTimeOffset(2026, 8, 4, 16, 3, 22, TimeSpan.FromHours(2));

        Assert.That(ReportHeaders.FreshnessNote(freshness, watermark), Is.EqualTo(sentence));
    }
}
