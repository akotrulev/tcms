using Tcms.Tracker.Releases.Changes;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>"Since yesterday" starts at 00:00 UTC of the previous working day (plan 051 spec). December 2026's 14th is a Monday.</summary>
[TestFixture]
public sealed class WorkingDaysTests
{
    [TestCase(14, 11, TestName = "Should_StartOnFriday_When_ItIsMonday")]
    [TestCase(15, 14, TestName = "Should_StartOnMonday_When_ItIsTuesday")]
    [TestCase(16, 15, TestName = "Should_StartOnTuesday_When_ItIsWednesday")]
    [TestCase(17, 16, TestName = "Should_StartOnWednesday_When_ItIsThursday")]
    [TestCase(18, 17, TestName = "Should_StartOnThursday_When_ItIsFriday")]
    [TestCase(19, 18, TestName = "Should_StartOnFriday_When_ItIsSaturday")]
    [TestCase(20, 18, TestName = "Should_StartOnFriday_When_ItIsSunday")]
    public void Should_StartAtMidnightOfThePreviousWorkingDay(int today, int previous) =>
        Assert.That(
            WorkingDays.StartOfPrevious(new DateTimeOffset(2026, 12, today, 9, 0, 0, TimeSpan.Zero)),
            Is.EqualTo(new DateTimeOffset(2026, 12, previous, 0, 0, 0, TimeSpan.Zero)));

    [Test]
    public void Should_TakeTheDayInUtc_When_TheInstantCarriesAnOffset() =>
        Assert.That(
            WorkingDays.StartOfPrevious(new DateTimeOffset(2026, 12, 15, 1, 0, 0, TimeSpan.FromHours(2))),
            Is.EqualTo(new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.Zero)));
}
