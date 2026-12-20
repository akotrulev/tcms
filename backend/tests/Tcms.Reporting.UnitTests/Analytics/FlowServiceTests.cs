using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using Tcms.Http.Contract;
using Tcms.Reporting.Analytics;

namespace Tcms.Reporting.UnitTests.Analytics;

/// <summary>
/// The cumulative flow and the fourth band that keeps it honest. Ported from
/// <c>backend/src/test/java/com/tcms/reporting/analytics/FlowServiceTest.java</c>.
/// </summary>
[TestFixture]
public sealed class FlowServiceTests
{
    private static readonly Guid Project = new("54c00000-0000-4000-8000-000000000001");
    private static readonly DateTimeOffset Today = At("2026-09-02T12:00:00Z");
    private static readonly DateTimeOffset LongAgo = At("2026-01-05T09:00:00Z");

    [Test]
    public async Task Should_PutItInTheFourthBand_When_TheCurrentStatusWasEnteredAfterTheDate()
    {
        var report = await ReportOverAsync(12, new FlowIssue(LongAgo, Today.AddDays(-1), null, "IN_PROGRESS"));

        Assert.Multiple(() =>
        {
            Assert.That(report.Points[0].BeforeCurrentStatus, Is.EqualTo(1));
            Assert.That(report.Points[0].NotStarted, Is.Zero);
            Assert.That(report.Points[0].InFlight, Is.Zero);
        });
    }

    [Test]
    public async Task Should_LeaveTheFourthBandEmpty_When_ThePointIsTheNewest()
    {
        var report = await ReportOverAsync(
            12,
            new(LongAgo, Today.AddDays(-1), null, "IN_PROGRESS"),
            new(LongAgo, Today.AddHours(-1), null, "NOT_STARTED"));

        var newest = report.Points[^1];
        Assert.Multiple(() =>
        {
            Assert.That(newest.BeforeCurrentStatus, Is.Zero);
            Assert.That(newest.InFlight, Is.EqualTo(1));
            Assert.That(newest.NotStarted, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_CountItDone_When_ItWasReopenedSince()
    {
        var report = await ReportOverAsync(
            26, new FlowIssue(LongAgo, Today.AddDays(-1), At("2026-07-15T10:00:00Z"), "IN_PROGRESS"));

        var point = report.Points.Last(candidate => candidate.Date <= At("2026-08-05T00:00:00Z"));
        Assert.Multiple(() =>
        {
            Assert.That(point.Done, Is.EqualTo(1));
            Assert.That(point.InFlight, Is.Zero);
        });
    }

    [Test]
    public async Task Should_LeaveItOut_When_ItDidNotExistAtThePoint()
    {
        var born = At("2026-08-20T09:00:00Z");

        var report = await ReportOverAsync(12, new FlowIssue(born, born, null, "NOT_STARTED"));

        var oldest = report.Points[0];
        Assert.That(oldest.NotStarted + oldest.InFlight + oldest.Done + oldest.BeforeCurrentStatus, Is.Zero);
    }

    [Test]
    public async Task Should_SayTheShapeIsUnknownAndStillServeIt_When_MoreThanAThirdAreUnknownAtTheStart()
    {
        var report = await ReportOverAsync(
            12,
            new(LongAgo, Today.AddHours(-1), null, "IN_PROGRESS"),
            new(LongAgo, Today.AddHours(-1), null, "IN_PROGRESS"),
            new(LongAgo, LongAgo, null, "NOT_STARTED"));

        Assert.Multiple(() =>
        {
            Assert.That(report.Sufficiency.Sufficient, Is.False);
            Assert.That(
                report.Sufficiency.Reason,
                Is.EqualTo("More than a third of the issues at the start of this window have no recorded status for that date."));
            Assert.That(report.Points, Is.Not.Empty);
        });
    }

    [Test]
    public async Task Should_BeSufficient_When_ExactlyAThirdAreUnknownAtTheStart()
    {
        var report = await ReportOverAsync(
            12,
            new(LongAgo, Today.AddHours(-1), null, "IN_PROGRESS"),
            new(LongAgo, LongAgo, null, "IN_PROGRESS"),
            new(LongAgo, LongAgo, null, "NOT_STARTED"));

        Assert.Multiple(() =>
        {
            Assert.That(report.Sufficiency.Sufficient, Is.True);
            Assert.That(report.Sufficiency.Reason, Is.Null);
        });
    }

    [Test]
    public async Task Should_SayThereAreNoIssues_When_TheProjectHasNone()
    {
        var report = await ReportOverAsync(12);

        Assert.Multiple(() =>
        {
            Assert.That(report.Sufficiency.Sufficient, Is.False);
            Assert.That(report.Sufficiency.Reason, Is.EqualTo("This project has no issues yet."));
        });
    }

    [Test]
    public async Task Should_ServeAsManyWeeklyPointsAsTheWindowEndingToday_When_Asked()
    {
        var report = await ReportOverAsync(8, new FlowIssue(LongAgo, LongAgo, null, "NOT_STARTED"));

        Assert.Multiple(() =>
        {
            Assert.That(report.WindowWeeks, Is.EqualTo(8));
            Assert.That(report.Points, Has.Count.EqualTo(8));
            Assert.That(report.Points[0].Date, Is.EqualTo(At("2026-07-15T00:00:00Z")));
            Assert.That(report.Points[^1].Date, Is.EqualTo(At("2026-09-02T00:00:00Z")));
        });
    }

    [Test]
    public async Task Should_ReadEveryIssueCreatedBeforeTomorrow_When_Asked()
    {
        var facts = new AnalyticsFacts();

        await FlowService.ComputeAsync(facts, new FakeTimeProvider(Today), null, Project, 8, CancellationToken.None);

        Assert.That(facts.AskedBound, Is.EqualTo(At("2026-09-03T00:00:00Z")));
    }

    private static Task<CumulativeFlowReport> ReportOverAsync(int weeks, params FlowIssue[] population) =>
        FlowService.ComputeAsync(
            new AnalyticsFacts { Population = population },
            new FakeTimeProvider(Today),
            null,
            Project,
            weeks,
            CancellationToken.None);

    private static DateTimeOffset At(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
}
