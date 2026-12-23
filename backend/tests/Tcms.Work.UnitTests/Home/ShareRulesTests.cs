using System.Globalization;
using Tcms.Http.Contract;
using Tcms.Work.Home;

namespace Tcms.Work.UnitTests.Home;

/// <summary>The AI share's percent, 30 days, 12 weeks and baseline (plan 049 TP-096, TP-097).</summary>
[TestFixture]
public sealed class ShareRulesTests
{
    private static readonly DateOnly Week = new(2026, 12, 14);

    [TestCase(0, 0, null)]
    [TestCase(0, 1, 0)]
    [TestCase(1, 1, 100)]
    [TestCase(1, 8, 13)]
    [TestCase(3, 8, 38)]
    [TestCase(1, 3, 33)]
    [TestCase(2, 3, 67)]
    [TestCase(1, 200, 1)]
    [TestCase(1, 201, 0)]
    public void Should_RoundTheShareHalfUp_AndGiveNoneForNoChange(int ai, int total, int? percent) =>
        Assert.That(ShareRules.Percent(ai, total), Is.EqualTo(percent));

    [Test]
    public void Should_StartTheLast30Days_30Times24HoursBeforeNow() =>
        Assert.That(ShareRules.RecentStart(Utc("2027-01-20T09:00:00Z")), Is.EqualTo(Utc("2026-12-21T09:00:00Z")));

    [TestCase("2026-12-21T00:00:00Z", "2026-10-05", "2026-12-21")]
    [TestCase("2026-12-20T23:59:59Z", "2026-09-28", "2026-12-14")]
    [TestCase("2026-12-23T09:00:00Z", "2026-10-05", "2026-12-21")]
    [TestCase("2027-01-03T12:00:00Z", "2026-10-12", "2026-12-28")]
    [TestCase("2027-03-08T00:00:00Z", "2026-12-21", "2027-03-08")]
    [TestCase("2026-12-21T01:00:00+02:00", "2026-09-28", "2026-12-14")]
    public void Should_EndThe12WeeksWithTheCurrentOne_StartingOnMondayUtc(string now, string first, string last)
    {
        var weeks = ShareRules.WeekStarts(Utc(now));

        Assert.Multiple(() =>
        {
            Assert.That(weeks, Has.Count.EqualTo(12));
            Assert.That(weeks[0], Is.EqualTo(Day(first)));
            Assert.That(weeks[^1], Is.EqualTo(Day(last)));
            Assert.That(weeks.Select(week => week.DayOfWeek), Is.All.EqualTo(DayOfWeek.Monday));
            Assert.That(weeks, Is.Ordered.Ascending);
            Assert.That(weeks, Is.Unique);
        });
    }

    [Test]
    public void Should_HoldTheBaselineFor30Days_FromMidnightUtcOfItsFirstDay() =>
        Assert.That(
            ShareRules.BaselineWindow(Day("2026-12-16")),
            Is.EqualTo((Utc("2026-12-16T00:00:00Z"), Utc("2027-01-15T00:00:00Z"))));

    [TestCase("2026-12-15T23:59:59Z", 1)]
    [TestCase("2026-12-16T00:00:00Z", 1)]
    [TestCase("2026-12-17T00:00:00Z", 2)]
    [TestCase("2027-01-14T23:59:59Z", 30)]
    [TestCase("2027-01-15T00:00:00Z", null)]
    [TestCase("2027-06-01T00:00:00Z", null)]
    public void Should_SayWhichOfThe30DaysTodayIs_UntilTheyAreOver(string now, int? day) =>
        Assert.That(ShareRules.BaselineDay(Day("2026-12-16"), Utc(now)), Is.EqualTo(day));

    [Test]
    public void Should_CountEachKindOfActorInItsGroup_OverTheLast30Days()
    {
        ShareTally[] tallies =
        [
            Tally(HomeActorKind.SERVER_AGENT, recent: 1),
            Tally(HomeActorKind.ASSISTANT, recent: 2),
            Tally(HomeActorKind.PERSON, recent: 4),
            Tally(HomeActorKind.CI, recent: 8),
            Tally(HomeActorKind.PULL_REQUEST, recent: 16),
        ];

        Assert.That(ShareRules.Recent(tallies), Is.EqualTo(new ChangeCounts(ai: 3, automatic: 24, people: 4, percent: 10)));
    }

    [Test]
    public void Should_GiveNoPercent_When_NothingChanged() =>
        Assert.That(ShareRules.Recent([]), Is.EqualTo(new ChangeCounts(ai: 0, automatic: 0, people: 0, percent: null)));

    [Test]
    public void Should_GiveOneEntryForEachWeek_AndSumTheTalliesThatShareOne()
    {
        ShareTally[] tallies =
        [
            new(HomeActorKind.ASSISTANT, Week, Changes: 1, Recent: 0, Baseline: 0),
            new(HomeActorKind.PERSON, Week, Changes: 3, Recent: 0, Baseline: 0),
            new(HomeActorKind.PERSON, Week.AddDays(-14), Changes: 5, Recent: 0, Baseline: 0),
        ];

        var weeks = ShareRules.Weeks([Week.AddDays(-7), Week], tallies);

        Assert.That(
            weeks.Select(week => (week.WeekStart, week.Counts)),
            Is.EqualTo(new[]
            {
                (Utc("2026-12-07T00:00:00Z"), new ChangeCounts(ai: 0, automatic: 0, people: 0, percent: null)),
                (Utc("2026-12-14T00:00:00Z"), new ChangeCounts(ai: 1, automatic: 0, people: 3, percent: 25)),
            }));
    }

    [Test]
    public void Should_GiveTheDayAndNoFigures_While_TheBaselineIsMeasured()
    {
        var baseline = ShareRules.BaselineOf(
            Day("2026-12-16"), Utc("2026-12-17T09:00:00Z"), [new(HomeActorKind.PERSON, Week, 4, 4, 4)]);

        Assert.That(baseline, Is.EqualTo(new Baseline(counts: null, day: 2)));
    }

    [Test]
    public void Should_GiveTheFiguresOfTheWindowAndNoDay_Once_TheBaselineIsOver()
    {
        ShareTally[] tallies =
        [
            new(HomeActorKind.ASSISTANT, Week, Changes: 9, Recent: 9, Baseline: 3),
            new(HomeActorKind.PERSON, Week, Changes: 9, Recent: 9, Baseline: 5),
        ];

        var baseline = ShareRules.BaselineOf(Day("2026-12-16"), Utc("2027-01-15T00:00:00Z"), tallies);

        Assert.That(
            baseline,
            Is.EqualTo(new Baseline(counts: new ChangeCounts(ai: 3, automatic: 0, people: 5, percent: 38), day: null)));
    }

    private static ShareTally Tally(HomeActorKind kind, int recent) => new(kind, Week, recent, recent, 0);

    private static DateTimeOffset Utc(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);

    private static DateOnly Day(string day) => DateOnly.Parse(day, CultureInfo.InvariantCulture);
}
