using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Cases;

namespace Tcms.Tracker.UnitTests.Releases.Cases;

/// <summary>Plan 047 §2's tables: which result counts, how a case reads by it and what the cases say (test plan TP-052–TP-063).</summary>
[TestFixture]
public sealed class CaseResultRulesTests
{
    private const string Stack = "Backend";

    private static readonly DateTime DoneAt = new(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);

    private static Guid Id(int number) => new(number, 0, 0, new byte[8]);

    private static CaseExecution Execution(
        string? statusKind = "PASSED", double secondsAfterDone = 1, string? runStack = Stack, int number = 1) =>
        new(
            Id(1), Id(100 + number), runStack, statusKind, DoneAt.AddSeconds(secondsAfterDone),
            Id(200 + number), $"TR-{number}", null);

    [Test]
    public void Should_ReadAsNotRun_When_ThereIsNoResult() =>
        Assert.That(CaseResultRules.OutcomeOf(null, DoneAt), Is.EqualTo(ReleaseCaseOutcome.NOT_RUN));

    [TestCase("PASSED")]
    [TestCase("FAILED")]
    [TestCase("BLOCKED")]
    public void Should_ReadAsStale_When_TheResultIsFromBeforeTheCutOff(string statusKind) =>
        Assert.That(
            CaseResultRules.OutcomeOf(Execution(statusKind, secondsAfterDone: -1), DoneAt),
            Is.EqualTo(ReleaseCaseOutcome.STALE));

    [TestCase(0)]
    [TestCase(1)]
    public void Should_CountTheResult_When_ItWasExecutedAtTheCutOffOrLater(int seconds) =>
        Assert.That(
            CaseResultRules.OutcomeOf(Execution(secondsAfterDone: seconds), DoneAt), Is.EqualTo(ReleaseCaseOutcome.PASSED));

    [Test]
    public void Should_CountAnOldResult_When_ThereIsNoCutOff() =>
        Assert.That(
            CaseResultRules.OutcomeOf(Execution(secondsAfterDone: -3600), cutOff: null),
            Is.EqualTo(ReleaseCaseOutcome.PASSED));

    [TestCase("PASSED", ReleaseCaseOutcome.PASSED)]
    [TestCase("FAILED", ReleaseCaseOutcome.FAILED)]
    [TestCase("BLOCKED", ReleaseCaseOutcome.BLOCKED_OR_SKIPPED)]
    [TestCase("SKIPPED", ReleaseCaseOutcome.BLOCKED_OR_SKIPPED)]
    [TestCase("UNTESTED", ReleaseCaseOutcome.NOT_RUN)]
    [TestCase("RETEST", ReleaseCaseOutcome.NOT_RUN)]
    [TestCase("WIP", ReleaseCaseOutcome.NOT_RUN)]
    [TestCase(null, ReleaseCaseOutcome.NOT_RUN)]
    public void Should_ReadByTheKindOfTheStatus_When_TheResultCounts(string? statusKind, ReleaseCaseOutcome outcome) =>
        Assert.That(CaseResultRules.OutcomeOf(Execution(statusKind), DoneAt), Is.EqualTo(outcome));

    [Test]
    public void Should_NameNoKind_When_TheResultHasNoStatus() =>
        Assert.That(
            (CaseResultRules.KindOf(Execution(statusKind: null)), CaseResultRules.KindOf(Execution("WIP"))),
            Is.EqualTo(((StatusKind?)null, (StatusKind?)StatusKind.WIP)));

    [TestCase("Backend", false, true)]
    [TestCase("BACKEND", false, true)]
    [TestCase("Frontend", false, false)]
    [TestCase("Frontend", true, false)]
    [TestCase(null, true, true)]
    [TestCase(null, false, false)]
    public void Should_MatchTheStackByNameOrByBeingTheOnlyOne_When_ARunNamesItOrNot(
        string? runStack, bool onlyStack, bool expected) =>
        Assert.That(CaseResultRules.IsOfTheStack(runStack, Stack, onlyStack), Is.EqualTo(expected));

    [Test]
    public void Should_TakeTheNewestOfTheStack_When_SeveralRunsRecordedTheCase()
    {
        var older = Execution("FAILED", secondsAfterDone: 1, number: 1);
        var newer = Execution("PASSED", secondsAfterDone: 2, runStack: "backend", number: 2);
        var unnamed = Execution("BLOCKED", secondsAfterDone: 3, runStack: null, number: 3);
        var otherStack = Execution("FAILED", secondsAfterDone: 4, runStack: "Frontend", number: 4);

        Assert.That(
            (
                CaseResultRules.CountedOf([older, newer, unnamed, otherStack], Stack, onlyStackWithTheVersion: false),
                CaseResultRules.CountedOf([older, newer, unnamed, otherStack], Stack, onlyStackWithTheVersion: true)),
            Is.EqualTo((newer, unnamed)));
    }

    [Test]
    public void Should_TakeTheLaterExecution_When_TwoWereRecordedAtTheSameInstant()
    {
        var first = Execution("PASSED", number: 1);
        var second = Execution("FAILED", number: 2);

        Assert.That(CaseResultRules.CountedOf([second, first], Stack, true), Is.EqualTo(second));
    }

    [Test]
    public void Should_CountNothing_When_NoRunIsOfTheStack() =>
        Assert.That(CaseResultRules.CountedOf([Execution(runStack: "Frontend")], Stack, true), Is.Null);

    [Test]
    public void Should_CutAtTheStatusTime_When_TheIssueIsDone() =>
        Assert.That(
            CaseResultRules.CutOffOf(IssueStatusKind.DONE, DoneAt, [DoneAt.AddMinutes(-5)]), Is.EqualTo(DoneAt));

    [TestCase(IssueStatusKind.NOT_STARTED)]
    [TestCase(IssueStatusKind.IN_PROGRESS)]
    public void Should_CutNothingOff_When_TheIssueIsNotDone(IssueStatusKind kind) =>
        Assert.That(CaseResultRules.CutOffOf(kind, DoneAt, []), Is.Null);

    [Test]
    public void Should_CutNothingOff_When_AVerdictsOwnMoveMadeTheIssueDone() =>
        Assert.That(
            CaseResultRules.CutOffOf(IssueStatusKind.DONE, DoneAt, [DoneAt.AddMinutes(-5), DoneAt]), Is.Null);

    [TestCase(ReleaseCaseOutcome.PASSED)]
    [TestCase(ReleaseCaseOutcome.NOT_RUN)]
    [TestCase(ReleaseCaseOutcome.STALE)]
    [TestCase(ReleaseCaseOutcome.BLOCKED_OR_SKIPPED)]
    public void Should_SuggestFail_When_AnyCaseFailed(ReleaseCaseOutcome other) =>
        Assert.That(
            CaseResultRules.SuggestedOf(IssueStatusKind.DONE, [other, ReleaseCaseOutcome.FAILED]),
            Is.EqualTo(ReleaseIssueCasesSuggestedResult.FAIL));

    [Test]
    public void Should_SuggestPass_When_EveryCaseOfAtLeastOnePassed() =>
        Assert.That(
            CaseResultRules.SuggestedOf(IssueStatusKind.DONE, [ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.PASSED]),
            Is.EqualTo(ReleaseIssueCasesSuggestedResult.PASS));

    [Test]
    public void Should_SuggestNothing_When_NoCaseIsLinked() =>
        Assert.That(CaseResultRules.SuggestedOf(IssueStatusKind.DONE, []), Is.Null);

    [TestCase(ReleaseCaseOutcome.NOT_RUN)]
    [TestCase(ReleaseCaseOutcome.STALE)]
    [TestCase(ReleaseCaseOutcome.BLOCKED_OR_SKIPPED)]
    public void Should_SuggestNothing_When_OneCaseNeitherPassedNorFailed(ReleaseCaseOutcome other) =>
        Assert.That(CaseResultRules.SuggestedOf(IssueStatusKind.DONE, [ReleaseCaseOutcome.PASSED, other]), Is.Null);

    [TestCase(ReleaseCaseOutcome.PASSED)]
    [TestCase(ReleaseCaseOutcome.FAILED)]
    public void Should_SuggestNothing_When_TheIssueIsNotDone(ReleaseCaseOutcome outcome) =>
        Assert.That(CaseResultRules.SuggestedOf(IssueStatusKind.IN_PROGRESS, [outcome]), Is.Null);

    [Test]
    public void Should_CountEachOutcomeAndListTheIdsInOrder_When_CasesAreLinked()
    {
        (Guid, ReleaseCaseOutcome)[] cases =
        [
            (Id(1), ReleaseCaseOutcome.PASSED),
            (Id(2), ReleaseCaseOutcome.FAILED),
            (Id(3), ReleaseCaseOutcome.BLOCKED_OR_SKIPPED),
            (Id(4), ReleaseCaseOutcome.NOT_RUN),
            (Id(5), ReleaseCaseOutcome.NOT_RUN),
            (Id(6), ReleaseCaseOutcome.STALE),
        ];

        var counts = CaseResultRules.CountsOf(cases, toReview: 3);

        Assert.Multiple(() =>
        {
            Assert.That(
                (counts.Linked, counts.Passed, counts.Failed, counts.BlockedOrSkipped, counts.NotRun, counts.Stale, counts.ToReview),
                Is.EqualTo((6, 1, 1, 1, 2, 1, 3)));
            Assert.That(counts.CaseIds, Is.EqualTo(cases.Select(item => item.Item1)));
        });
    }
}
