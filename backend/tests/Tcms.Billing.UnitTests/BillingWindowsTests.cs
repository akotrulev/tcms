namespace Tcms.Billing.UnitTests;

/// <summary>The month, year and quarter the summaries count in.</summary>
[TestFixture]
public sealed class BillingWindowsTests
{
    [Test]
    public void Should_SpanTheWholeMonth_When_TheDayIsInALeapFebruary() =>
        Assert.That(
            BillingWindows.MonthOf(new DateOnly(2028, 2, 10)), Is.EqualTo((new DateOnly(2028, 2, 1), new DateOnly(2028, 2, 29))));

    [Test]
    public void Should_RunFromNewYearToNewYearInUtc_When_AYearIsAsked()
    {
        var (from, to) = BillingWindows.YearOf(new DateOnly(2026, 12, 31));

        Assert.Multiple(() =>
        {
            Assert.That(from, Is.EqualTo(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.That(to, Is.EqualTo(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.That(from.Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [Test]
    public void Should_StillAnswer_When_TheYearIsTheLastOne() =>
        Assert.That(BillingWindows.YearOf(new DateOnly(9999, 6, 1)).To, Is.EqualTo(DateTime.MaxValue));

    [TestCase("2026-07-01", true)]
    [TestCase("2026-09-30", true)]
    [TestCase("2026-06-30", false)]
    [TestCase("2026-10-01", false)]
    [TestCase("2025-08-10", false)]
    public void Should_CountFromTheQuartersStartToTheMonthsEnd_When_TodayIsInAugust(string worked, bool counted) =>
        Assert.That(
            BillingWindows.InQuarterToDate(
                DateOnly.ParseExact(worked, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                new DateOnly(2026, 9, 2)),
            Is.EqualTo(counted));
}
