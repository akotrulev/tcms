using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using Tcms.Http.Contract;
using Tcms.Reporting.Analytics;
using ReleaseIssue = Tcms.Reporting.Analytics.ReleaseIssue;

namespace Tcms.Reporting.UnitTests.Analytics;

/// <summary>
/// The burn-up's arithmetic: scope added after the release was created is reported apart from what was there when it was
/// planned. Ported from <c>backend/src/test/java/com/tcms/reporting/analytics/BurnUpServiceTest.java</c>.
/// </summary>
[TestFixture]
public sealed class BurnUpServiceTests
{
    private static readonly Guid Project = new("54a00000-0000-4000-8000-000000000001");
    private static readonly Guid Release = new("54a00000-0000-4000-8000-000000000002");
    private static readonly DateTimeOffset Created = At("2026-07-01T09:00:00Z");
    private static readonly DateTimeOffset Now = At("2026-09-02T12:00:00Z");

    [Test]
    public async Task Should_CountLateScopeApart_When_AssignedStrictlyAfterTheReleaseWasCreated()
    {
        var report = await ReportOverAsync(
            new(Created.AddHours(-1), null),
            new(Created, null),
            new(Created.AddMinutes(5), null),
            new(Created.AddDays(42), null));

        Assert.Multiple(() =>
        {
            Assert.That(report.CountedTotal, Is.EqualTo(4));
            Assert.That(report.ScopeAddedAfterCreation, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_StepTheTotalOnTheWeekItArrived_When_ScopeIsAddedLate()
    {
        var report = await ReportOverAsync(
            new(Created, At("2026-07-20T10:00:00Z")),
            new(Created, null),
            new(At("2026-08-12T10:00:00Z"), null));

        Assert.Multiple(() =>
        {
            Assert.That(PointOn(report, "2026-08-05").TotalScope, Is.EqualTo(2));
            Assert.That(PointOn(report, "2026-08-19").TotalScope, Is.EqualTo(3));
            Assert.That(report.Points.Select(point => Day(point.Date)).Last(), Is.EqualTo("2026-09-02"));
        });
    }

    [Test]
    public async Task Should_EndOnToday_When_TodayIsInsideAWeek()
    {
        var report = await ReportAtAsync(At("2026-07-10T12:00:00Z"), new ReleaseIssue(Created, null));

        Assert.That(
            report.Points.Select(point => Day(point.Date)),
            Is.EqualTo(new[] { "2026-07-01", "2026-07-08", "2026-07-10" }));
    }

    [Test]
    public async Task Should_ServeOnePoint_When_TheClockIsBehindTheRelease()
    {
        var report = await ReportAtAsync(At("2026-06-28T12:00:00Z"), new ReleaseIssue(Created, null));

        Assert.That(report.Points.Select(point => Day(point.Date)), Is.EqualTo(new[] { "2026-07-01" }));
    }

    [Test]
    public async Task Should_CountDoneFromTheDayItFinished_When_DoneLateInTheDay()
    {
        var report = await ReportOverAsync(new ReleaseIssue(Created, At("2026-08-12T23:59:00Z")));

        Assert.Multiple(() =>
        {
            Assert.That(PointOn(report, "2026-08-05").Done, Is.Zero);
            Assert.That(PointOn(report, "2026-08-12").Done, Is.EqualTo(1));
            Assert.That(report.DoneTotal, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_CountAnIssueInScopeButNotDone_When_ItOnlyTargetsTheRelease()
    {
        var report = await ReportOverAsync(
            new ReleaseIssue(Created.AddHours(-1), At("2026-08-12T10:00:00Z")),
            new ReleaseIssue(Created.AddHours(-1), null));

        Assert.Multiple(() =>
        {
            Assert.That(report.CountedTotal, Is.EqualTo(2), "targeting and in are scope");
            Assert.That(report.DoneTotal, Is.EqualTo(1), "only the one moved in is done");
            Assert.That(PointOn(report, "2026-08-12").TotalScope, Is.EqualTo(2));
            Assert.That(PointOn(report, "2026-08-12").Done, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_SayNothingTargetsTheRelease_When_NoIssueDoes()
    {
        var report = await ReportOverAsync();

        Assert.Multiple(() =>
        {
            Assert.That(report.Sufficiency.Sufficient, Is.False);
            Assert.That(report.Sufficiency.Reason, Is.EqualTo("No story-level issue is targeting this release yet."));
            Assert.That(report.Points, Is.Empty);
        });
    }

    [Test]
    public async Task Should_SayTheBaselineIsTheImport_When_EveryIssueOfAClosedReleaseWasAssignedLate()
    {
        var report = await ReportOverClosedAsync(
            new(Created.AddMinutes(1), null),
            new(Created.AddMinutes(1), null),
            new(Created.AddMinutes(2), null));

        Assert.Multiple(() =>
        {
            Assert.That(report.Sufficiency.Sufficient, Is.False);
            Assert.That(
                report.Sufficiency.Reason,
                Is.EqualTo("Every issue was assigned after this release was created — the original-scope baseline is the import, not a plan."));
            Assert.That(report.ScopeAddedAfterCreation, Is.EqualTo(3));
            Assert.That(report.Points, Is.Empty);
        });
    }

    [Test]
    public async Task Should_DrawTheChart_When_EveryIssueOfAnOpenReleaseWasAssignedAfterItWasCreated()
    {
        var report = await ReportOverAsync(
            new(Created.AddDays(1), Created.AddDays(8)),
            new(Created.AddDays(2), null));

        Assert.Multiple(() =>
        {
            Assert.That(report.Sufficiency.Sufficient, Is.True);
            Assert.That(report.Sufficiency.Reason, Is.Null);
            Assert.That(report.CountedTotal, Is.EqualTo(2));
            Assert.That(report.DoneTotal, Is.EqualTo(1));
            Assert.That(report.Points, Is.Not.Empty);
            Assert.That(report.Points[^1].Done, Is.EqualTo(1));
            Assert.That(report.Points[^1].TotalScope, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_AnswerNothing_When_TheReleaseIdNamesNothingInTheProject()
    {
        var report = await BurnUpService.ComputeAsync(
            new AnalyticsFacts(), new FakeTimeProvider(Now), null, Project, Release, CancellationToken.None);

        Assert.That(report, Is.Null);
    }

    private static Task<BurnUpReport> ReportOverAsync(params ReleaseIssue[] scope) => ReportAtAsync(Now, scope);

    private static Task<BurnUpReport> ReportOverClosedAsync(params ReleaseIssue[] scope) =>
        ReportWithAsync(Now, true, scope);

    private static Task<BurnUpReport> ReportAtAsync(DateTimeOffset now, params ReleaseIssue[] scope) =>
        ReportWithAsync(now, false, scope);

    private static async Task<BurnUpReport> ReportWithAsync(DateTimeOffset now, bool closed, ReleaseIssue[] scope)
    {
        var facts = new AnalyticsFacts { Release = new(Release, "2.4", Created, closed), Scope = scope };
        var report = await BurnUpService.ComputeAsync(
            facts, new FakeTimeProvider(now), null, Project, Release, CancellationToken.None);
        return report ?? throw new AssertionException("The release exists, so there is a report.");
    }

    /// <summary>The last point on or before the day: what a chart would draw at that date.</summary>
    private static BurnUpPoint PointOn(BurnUpReport report, string day) =>
        report.Points.Last(point => string.CompareOrdinal(Day(point.Date), day) <= 0);

    private static string Day(DateTimeOffset date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTimeOffset At(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
}
