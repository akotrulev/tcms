using System.Globalization;
using Tcms.Execution.Schedules;

namespace Tcms.Execution.UnitTests.Schedules;

/// <summary>
/// The cron parser in isolation. The first fixtures are <c>backend/src/test/java/com/tcms/execution/CronScheduleTest.java</c>,
/// literal for literal; the rest pin where this reads beside Spring's <c>CronExpression</c> (plan 028 D33).
/// </summary>
[TestFixture]
public sealed class CronScheduleTests
{
    private const string WeekdayMorning = "0 0 7 * * MON-FRI";
    private const string Sofia = "Europe/Sofia";

    [TestCase("2026-01-12T01:00:00Z", "2026-01-12T05:00:00Z", TestName = "Should_Fire0700Local_When_SofiaIsAtPlusTwo")]
    [TestCase("2026-07-13T00:00:00Z", "2026-07-13T04:00:00Z", TestName = "Should_Fire0700Local_When_SofiaIsAtPlusThree")]
    public void Should_FireAtWallClockTime_When_TheZoneShifts(string from, string expected) =>
        Assert.That(Next(WeekdayMorning, Sofia, from), Is.EqualTo(Instant(expected)));

    [Test]
    public void Should_AdvanceToTheNextSlot_When_AskedAtTheDueInstant() =>
        Assert.That(Next("0 * * * * *", "UTC", "2026-08-22T09:00:00Z"), Is.EqualTo(Instant("2026-08-22T09:01:00Z")));

    [TestCase("every monday please")]
    [TestCase("  ")]
    [TestCase(null)]
    [TestCase("0 7 * * MON-FRI", TestName = "Should_RefuseTheExpression_When_ItHasFiveFields")]
    [TestCase("0 0 7 * * *\0junk", TestName = "Should_RefuseTheExpression_When_ItHoldsANul")]
    public void Should_RefuseTheExpression_When_ItCannotBeRead(string? expression) =>
        Assert.Multiple(() =>
        {
            Assert.That(CronSchedule.Parse(expression, "UTC"), Is.Null);
            Assert.That(CronSchedule.IsExpression(expression), Is.False);
        });

    [TestCase("Europe/Sofiaa")]
    [TestCase("  ")]
    [TestCase(null)]
    public void Should_RefuseTheZone_When_ItIsUnknown(string? zoneId) =>
        Assert.Multiple(() =>
        {
            Assert.That(CronSchedule.Parse(WeekdayMorning, zoneId), Is.Null);
            Assert.That(CronSchedule.IsZone(zoneId), Is.False);
            Assert.That(CronSchedule.IsExpression(WeekdayMorning), Is.True, "only the zone was wrong");
        });

    [TestCase(Sofia)]
    [TestCase("UTC")]
    public void Should_KnowTheZone_When_ItIsAnIanaId(string zoneId) => Assert.That(CronSchedule.IsZone(zoneId), Is.True);

    [Test]
    public void Should_AnswerNothing_When_TheDateNeverArrives() =>
        Assert.That(CronSchedule.NextFireOf("0 0 3 30 2 *", "UTC", Instant("2026-01-02T00:00:00Z")), Is.Null);

    [Test]
    public void Should_RefuseBeforeParsing_When_TheExpressionIsOverTheCap()
    {
        var tooLong = "0 0 7 * * " + string.Concat(Enumerable.Repeat("MON,TUE,WED,THU,FRI,", 20));

        Assert.Multiple(() =>
        {
            Assert.That(tooLong, Has.Length.GreaterThan(CronSchedule.MaxExpression));
            Assert.That(CronSchedule.Parse(tooLong, "UTC"), Is.Null);
            Assert.That(CronSchedule.IsExpression(tooLong), Is.False);
        });
    }

    [Test]
    public void Should_Parse_When_BothHalvesCarrySurroundingSpaces() =>
        Assert.That(CronSchedule.Parse("  " + WeekdayMorning + "  ", "  " + Sofia + " "), Is.Not.Null);

    /// <summary>03:30 does not exist in Sofia on 29 March 2026. Spring skips the day; this fires as the gap ends.</summary>
    [Test]
    public void Should_FireAtTheEndOfTheGap_When_TheSlotDoesNotExistThatDay() =>
        Assert.That(Next("0 30 3 * * *", Sofia, "2026-03-28T12:00:00Z"), Is.EqualTo(Instant("2026-03-29T01:00:00Z")));

    /// <summary>03:30 happens twice in Sofia on 25 October 2026. Spring fires both; a daily schedule fires once here.</summary>
    [Test]
    public void Should_FireADailySlotOnce_When_TheHourRepeats() =>
        Assert.That(Next("0 30 3 * * *", Sofia, "2026-10-25T00:30:00Z"), Is.EqualTo(Instant("2026-10-26T01:30:00Z")));

    [Test]
    public void Should_FireInBothHours_When_AnHourlySlotMeetsTheRepeatedHour() =>
        Assert.That(Next("0 30 * * * *", Sofia, "2026-10-25T00:30:00Z"), Is.EqualTo(Instant("2026-10-25T01:30:00Z")));

    /// <summary>Both restricted means both, as Spring reads it: the first Friday the 13th of 2026 is in February.</summary>
    [Test]
    public void Should_NeedBothDays_When_DayOfMonthAndDayOfWeekAreRestricted() =>
        Assert.That(Next("0 0 0 13 * FRI", "UTC", "2026-01-01T00:00:00Z"), Is.EqualTo(Instant("2026-02-13T00:00:00Z")));

    /// <summary>1 January 2026 is a Thursday. Spring counts <c>*&#47;n</c> from Monday.</summary>
    [TestCase("0 0 0 * * */2", "2026-01-02T00:00:00Z", TestName = "Should_StepDaysFromMonday_When_TheStepIsTwo")]
    [TestCase("0 0 0 * * */3", "2026-01-04T00:00:00Z", TestName = "Should_StepDaysFromMonday_When_TheStepIsThree")]
    [TestCase("0 0 0 * * */7", "2026-01-05T00:00:00Z", TestName = "Should_StepDaysFromMonday_When_TheStepIsSeven")]
    public void Should_StepDaysFromMonday(string expression, string expected) =>
        Assert.That(Next(expression, "UTC", "2026-01-01T00:00:00Z"), Is.EqualTo(Instant(expected)));

    /// <summary>Forms <c>ZoneId.of</c> takes, or .NET finds and Java does not: each is refused.</summary>
    [TestCase("+02:00")]
    [TestCase("Z")]
    [TestCase("GMT+2")]
    [TestCase("UTC+02:00")]
    [TestCase("FLE Standard Time")]
    [TestCase("europe/sofia")]
    public void Should_RefuseTheZone_When_ItIsNotAnIanaIdAsWritten(string zoneId) =>
        Assert.That(CronSchedule.IsZone(zoneId), Is.False);

    private static DateTimeOffset? Next(string expression, string zoneId, string from) =>
        CronSchedule.NextFireOf(expression, zoneId, Instant(from));

    private static DateTimeOffset Instant(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);
}
