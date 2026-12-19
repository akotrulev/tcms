using Tcms.Execution.History;
using Tcms.Execution.UnitTests.Runs;
using Tcms.Http.Contract;
using static Tcms.Execution.UnitTests.Statistics.PlanRows;

namespace Tcms.Execution.UnitTests.History;

[TestFixture]
public sealed class CaseHistorySummariesTests
{
    private static CaseResult Result(StatusKind kind, int day, int version = 1, int configuration = 1, string? release = null) =>
        new(kind, version, TestIds.Of(configuration), Day(day), release);

    [Test]
    public void Should_CountEveryExecutionAndOnlyTheVerdictsAsPassedOrFailed_When_SummarisingAllVersions()
    {
        var summary = CaseHistorySummaries.Of(
            [Result(StatusKind.PASSED, 1), Result(StatusKind.BLOCKED, 3), Result(StatusKind.FAILED, 2)], 4, pinnedVersion: null);

        Assert.Multiple(() =>
        {
            Assert.That(summary.Executions, Is.EqualTo(3), "executions");
            Assert.That(summary.Passed, Is.EqualTo(1), "passed");
            Assert.That(summary.Failed, Is.EqualTo(1), "failed");
            Assert.That(summary.LastExecutedAt, Is.EqualTo(Day(3)), "last");
            Assert.That(summary.Scope, Is.EqualTo("All versions"), "scope");
            Assert.That(summary.CurrentVersionNo, Is.EqualTo(4), "current");
        });
    }

    [Test]
    public void Should_BeEmpty_When_NothingWasRecorded()
    {
        var summary = CaseHistorySummaries.Of([], 2, pinnedVersion: 2);

        Assert.That(
            summary,
            Is.EqualTo(new CaseHistorySummary(2, 0, 0, null, null, null, null, 0, "Current version (v2)")));
    }

    [Test]
    public void Should_DateTheBannerAtTheStartOfTheRunningStreak_When_ABlockedNightSitsInside()
    {
        var summary = CaseHistorySummaries.Of(
            [
                Result(StatusKind.FAILED, 1, release: "4.1"),
                Result(StatusKind.PASSED, 2),
                Result(StatusKind.FAILED, 3, release: "4.3"),
                Result(StatusKind.BLOCKED, 4),
                Result(StatusKind.FAILED, 5, release: "4.4"),
            ],
            1,
            null);

        Assert.Multiple(() =>
        {
            Assert.That(summary.FirstFailedAt, Is.EqualTo(Day(3)));
            Assert.That(summary.FirstFailedInRelease, Is.EqualTo("4.3"));
        });
    }

    [Test]
    public void Should_HaveNoStreak_When_TheLatestVerdictPassed() =>
        Assert.That(
            CaseHistorySummaries.CurrentFailingStreak([Result(StatusKind.FAILED, 1), Result(StatusKind.PASSED, 2)]), Is.Null);

    [Test]
    public void Should_CountChangesWithinOneVersionAndEnvironment_When_ResultsAlternate()
    {
        var flakiness = CaseHistorySummaries.Flakiness(
        [
            Result(StatusKind.PASSED, 1),
            Result(StatusKind.FAILED, 2, version: 2),
            Result(StatusKind.FAILED, 3, configuration: 2),
            Result(StatusKind.SKIPPED, 4),
            Result(StatusKind.FAILED, 5),
            Result(StatusKind.FAILED, 6),
        ]);

        Assert.That(flakiness, Is.EqualTo(0.5));
    }

    [Test]
    public void Should_HaveNoFlakiness_When_NoGroupHasTwoVerdicts() =>
        Assert.That(
            CaseHistorySummaries.Flakiness([Result(StatusKind.PASSED, 1), Result(StatusKind.FAILED, 2, version: 2)]), Is.Null);
}
