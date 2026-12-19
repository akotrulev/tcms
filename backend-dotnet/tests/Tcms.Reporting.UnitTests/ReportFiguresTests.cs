namespace Tcms.Reporting.UnitTests;

/// <summary>How a report writes a duration and orders a status breakdown.</summary>
[TestFixture]
public sealed class ReportFiguresTests
{
    [TestCase(-1, "—")]
    [TestCase(0, "—")]
    [TestCase(999, "0s")]
    [TestCase(45_000, "45s")]
    [TestCase(60_000, "1m 0s")]
    [TestCase(3_600_000, "1h 0m 0s")]
    [TestCase(8_043_999, "2h 14m 3s")]
    [TestCase(360_000_000, "100h 0m 0s")]
    public void Should_LeaveOutTheLeadingZeroUnits_When_WritingADuration(long milliseconds, string written) =>
        Assert.That(ReportFigures.Duration(milliseconds), Is.EqualTo(written));

    [Test]
    public void Should_PutAnUnknownKindLast_When_OrderingABreakdown()
    {
        string[] kinds = ["WIP", "PARKED", "FAILED", "PASSED"];

        Assert.That(kinds.OrderBy(ReportFigures.KindOrder), Is.EqualTo(new[] { "PASSED", "FAILED", "WIP", "PARKED" }));
    }

    [TestCase(0, "s")]
    [TestCase(1, "")]
    [TestCase(2, "s")]
    public void Should_UseTheSingular_When_TheCountIsOne(long count, string ending) =>
        Assert.That(ReportFigures.Plural(count), Is.EqualTo(ending));
}
