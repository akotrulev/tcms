namespace Tcms.Time.UnitTests;

/// <summary>The half-month cadence (016 D-a): the port of the Java <c>com.tcms.time.PeriodsTest</c>.</summary>
[TestFixture]
public sealed class PeriodsTests
{
    [TestCase("2026-09-07", "2026-09-01", "2026-09-15")]
    [TestCase("2026-09-15", "2026-09-01", "2026-09-15")]
    [TestCase("2026-09-16", "2026-09-16", "2026-09-30")]
    [TestCase("2026-02-20", "2026-02-16", "2026-02-28")]
    [TestCase("2028-02-20", "2028-02-16", "2028-02-29")]
    [TestCase("2026-04-30", "2026-04-16", "2026-04-30")]
    [TestCase("2026-12-31", "2026-12-16", "2026-12-31")]
    public void Should_AnswerTheHalfMonth_When_ADateFallsInIt(DateOnly date, DateOnly startsOn, DateOnly endsOn) =>
        Assert.That(Periods.Containing(date), Is.EqualTo(new PeriodBounds(startsOn, endsOn)));

    /// <summary>The property rather than more examples: a gap or an overlap loses or double-counts an hour.</summary>
    [Test]
    public void Should_TileTheYear_When_EveryDayIsAsked()
    {
        var days = Enumerable.Range(0, 365).Select(offset => new DateOnly(2026, 1, 1).AddDays(offset)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(
                days.Where(day => day < Periods.Containing(day).StartsOn || day > Periods.Containing(day).EndsOn), Is.Empty);
            Assert.That(
                days.Select(day => Periods.Containing(day).EndsOn.AddDays(1))
                    .Where(next => Periods.Containing(next).StartsOn != next),
                Is.Empty);
        });
    }
}
