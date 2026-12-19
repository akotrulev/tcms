namespace Tcms.Staffing.UnitTests;

[TestFixture]
public sealed class StaffingWindowTests
{
    private static readonly DateOnly Today = new(2026, 9, 17);

    [Test]
    public void Should_RunThreeMonthsFromTheFirstOfThisMonth_When_NoBoundIsSent() =>
        Assert.That(
            StaffingWindow.Of(null, null, Today), Is.EqualTo(new StaffingWindow(new(2026, 9, 1), new(2026, 12, 1))));

    [Test]
    public void Should_RunThreeMonthsFromTheStart_When_OnlyTheStartIsSent() =>
        Assert.That(StaffingWindow.Of(new(2026, 2, 10), null, Today).To, Is.EqualTo(new DateOnly(2026, 5, 10)));

    [Test]
    public void Should_KeepTheEndSent_When_ItIsWithinAYear() =>
        Assert.That(StaffingWindow.Of(new(2026, 1, 1), new(2027, 1, 2), Today).To, Is.EqualTo(new DateOnly(2027, 1, 2)));

    [Test]
    public void Should_StopAtThreeHundredAndSixtySixDaysOn_When_TheEndSentIsFurther() =>
        Assert.That(StaffingWindow.Of(new(2026, 1, 1), new(2030, 1, 1), Today).To, Is.EqualTo(new DateOnly(2027, 1, 2)));

    [Test]
    public void Should_EndOnTheLastDayThereIs_When_TheStartIsAtTheEndOfTheCalendar() =>
        Assert.That(StaffingWindow.Of(new(9999, 12, 1), null, Today).To, Is.EqualTo(DateOnly.MaxValue));
}
