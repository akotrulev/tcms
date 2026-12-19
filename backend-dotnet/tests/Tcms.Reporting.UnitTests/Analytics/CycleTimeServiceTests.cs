using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using Tcms.Http.Contract;
using Tcms.Reporting.Analytics;

namespace Tcms.Reporting.UnitTests.Analytics;

/// <summary>
/// Cycle time per issue type, what it was measured from and whether there was enough of it. Ported from
/// <c>backend/src/test/java/com/tcms/reporting/analytics/CycleTimeServiceTest.java</c>.
/// </summary>
[TestFixture]
public sealed class CycleTimeServiceTests
{
    private static readonly Guid Project = new("54b00000-0000-4000-8000-000000000001");
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-09-02T12:00:00Z", CultureInfo.InvariantCulture);

    [Test]
    public async Task Should_BandByTypeBiggestFirstThenByName_When_SeveralTypesCompleted()
    {
        var report = await ReportOverAsync(
            new("Bug", 3.1), new("Bug", 4.0),
            new("Story", 6.2), new("Story", 8.0), new("Story", 10.0),
            new("Task", 1.8), new("Task", 2.0));

        Assert.Multiple(() =>
        {
            Assert.That(report.Bands.Select(band => band.TypeName), Is.EqualTo(new[] { "Story", "Bug", "Task" }));
            Assert.That(report.Bands.Select(band => band.Count), Is.EqualTo(new[] { 3, 2, 2 }));
        });
    }

    [Test]
    public async Task Should_SayItMeasuredFromCreation_When_Answering()
    {
        var report = await ReportOverAsync(new CompletedIssue("Story", 1.0));

        Assert.Multiple(() =>
        {
            Assert.That(report.MeasuredFrom, Is.EqualTo(CycleTimeMeasuredFrom.CREATED));
            Assert.That(Enum.GetValues<CycleTimeMeasuredFrom>(), Has.Length.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_TakeTheNearestRank_When_ReportingTheMedianAndThe90th()
    {
        var report = await ReportOverAsync(
            new("Story", 100.0), new("Story", 1.0), new("Story", 4.0), new("Story", 2.0), new("Story", 3.0));

        Assert.Multiple(() =>
        {
            Assert.That(report.Bands.Select(band => band.MedianDays), Is.EqualTo(new[] { 3.0 }));
            Assert.That(report.Bands.Select(band => band.P90Days), Is.EqualTo(new[] { 100.0 }));
        });
    }

    [Test]
    public async Task Should_ServeTheBandsAndSayTheWindowIsThin_When_FewerThanFiveCompleted()
    {
        var report = await ReportOverAsync(new("Story", 6.2), new("Task", 1.8));

        Assert.Multiple(() =>
        {
            Assert.That(report.Sufficiency.Sufficient, Is.False);
            Assert.That(
                report.Sufficiency.Reason,
                Is.EqualTo("Only 2 issues were completed in the last 90 days — too few to report a median."));
            Assert.That(report.Bands, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_SayIssueWas_When_OneCompleted()
    {
        var report = await ReportOverAsync(new CompletedIssue("Story", 6.2));

        Assert.That(
            report.Sufficiency.Reason,
            Is.EqualTo("Only 1 issue was completed in the last 90 days — too few to report a median."));
    }

    [Test]
    public async Task Should_BeSufficient_When_FiveCompleted()
    {
        var report = await ReportOverAsync(
            new("Story", 1.0), new("Story", 2.0), new("Story", 3.0), new("Story", 4.0), new("Story", 5.0));

        Assert.Multiple(() =>
        {
            Assert.That(report.Sufficiency.Sufficient, Is.True);
            Assert.That(report.Sufficiency.Reason, Is.Null);
            Assert.That(report.Sufficiency.IssuesConsidered, Is.EqualTo(5));
        });
    }

    [Test]
    public async Task Should_BeInsufficientWithNoBands_When_NothingCompleted()
    {
        var report = await ReportOverAsync();

        Assert.Multiple(() =>
        {
            Assert.That(report.Sufficiency.Sufficient, Is.False);
            Assert.That(report.Bands, Is.Empty);
        });
    }

    [Test]
    public async Task Should_AskForTheWindowEndingNow_When_Reading()
    {
        var facts = new AnalyticsFacts();

        await CycleTimeService.ComputeAsync(facts, new FakeTimeProvider(Now), null, Project, 30, CancellationToken.None);

        Assert.That(facts.AskedBound, Is.EqualTo(Now.AddDays(-30)));
    }

    private static Task<CycleTimeReport> ReportOverAsync(params CompletedIssue[] completed) =>
        CycleTimeService.ComputeAsync(
            new AnalyticsFacts { Completed = completed }, new FakeTimeProvider(Now), null, Project, 90, CancellationToken.None);
}
