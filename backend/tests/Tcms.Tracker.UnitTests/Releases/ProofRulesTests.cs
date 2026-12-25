using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Cases;
using Tcms.Tracker.Releases.Proof;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>The proof-state and verdict tables of plan 051's spec ("The rules → Proof"), one row per table row.</summary>
[TestFixture]
public sealed class ProofRulesTests
{
    private const ReleaseCaseOutcome Passed = ReleaseCaseOutcome.PASSED;

    private const ReleaseCaseOutcome Failed = ReleaseCaseOutcome.FAILED;

    private const ReleaseCaseOutcome Blocked = ReleaseCaseOutcome.BLOCKED_OR_SKIPPED;

    private const ReleaseCaseOutcome NotRun = ReleaseCaseOutcome.NOT_RUN;

    private const ReleaseCaseOutcome Stale = ReleaseCaseOutcome.STALE;

    private static readonly DateTime FirstDone = new(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly DateTime SecondDone = new(2026, 3, 5, 9, 30, 0, DateTimeKind.Utc);

    private static readonly DateTime EnteredSince = new(2026, 3, 8, 16, 0, 0, DateTimeKind.Utc);

    [Test]
    public void Should_GiveNoLastDone_When_TheIssueWasNeverDone() =>
        Assert.That(ProofRules.LastDoneAtOf(IssueStatusKind.IN_PROGRESS, EnteredSince, firstDoneAt: null, []), Is.Null);

    [Test]
    public void Should_DateTheLastDoneFromTheCurrentStatus_When_TheIssueIsDone() =>
        Assert.That(
            ProofRules.LastDoneAtOf(IssueStatusKind.DONE, SecondDone, FirstDone, [FirstDone]), Is.EqualTo(SecondDone));

    [Test]
    public void Should_DateTheLastDoneFromThatDone_When_TheIssueWasReopenedOnce() =>
        Assert.That(
            ProofRules.LastDoneAtOf(IssueStatusKind.IN_PROGRESS, EnteredSince, FirstDone, [FirstDone]),
            Is.EqualTo(FirstDone));

    [Test]
    public void Should_DateTheLastDoneFromTheSecondDone_When_TheIssueWasReopenedTwice() =>
        Assert.That(
            ProofRules.LastDoneAtOf(IssueStatusKind.IN_PROGRESS, EnteredSince, FirstDone, [SecondDone, FirstDone]),
            Is.EqualTo(SecondDone));

    [Test]
    public void Should_KeepTheFirstDone_When_TheHistoryNamesNoMoveIntoADoneStatus() =>
        Assert.That(
            ProofRules.LastDoneAtOf(IssueStatusKind.IN_PROGRESS, EnteredSince, FirstDone, []), Is.EqualTo(FirstDone));

    private static ProofFacts Issue(
        ProofState state, bool built = true, bool blocked = false, params ReleaseCaseOutcome[] outcomes) =>
        new(built, blocked, state, outcomes);

    private static ProofFacts Proven() => Issue(ProofState.PROVEN, outcomes: Passed);

    [TestCase(true)]
    [TestCase(false)]
    public void Should_ReadAsNoCases_When_NoCaseIsLinked(bool built) =>
        Assert.That(ProofRules.StateOf(built, []), Is.EqualTo(ProofState.NO_CASES));

    [TestCase(true)]
    [TestCase(false)]
    public void Should_ReadAsFailing_When_OneCaseFailed(bool built) =>
        Assert.That(ProofRules.StateOf(built, [Passed, Failed, NotRun]), Is.EqualTo(ProofState.FAILING));

    [Test]
    public void Should_ReadAsProven_When_TheIssueIsBuiltAndEveryCasePassed() =>
        Assert.That(ProofRules.StateOf(built: true, [Passed, Passed]), Is.EqualTo(ProofState.PROVEN));

    [Test]
    public void Should_StillBeToTest_When_EveryCasePassedButTheIssueIsNotBuilt() =>
        Assert.That(ProofRules.StateOf(built: false, [Passed, Passed]), Is.EqualTo(ProofState.TO_TEST));

    [TestCase(NotRun)]
    [TestCase(Stale)]
    [TestCase(Blocked)]
    public void Should_BeToTest_When_ACaseOfABuiltIssueHasNotPassed(ReleaseCaseOutcome other) =>
        Assert.That(ProofRules.StateOf(built: true, [Passed, other]), Is.EqualTo(ProofState.TO_TEST));

    [TestCase(NotRun, true)]
    [TestCase(Stale, true)]
    [TestCase(Blocked, true)]
    [TestCase(Passed, false)]
    [TestCase(Failed, true)]
    public void Should_NameTheCaseToRun_When_ItHasNotPassed(ReleaseCaseOutcome outcome, bool toRun) =>
        Assert.That(ProofRules.IsToRun(outcome), Is.EqualTo(toRun));

    [Test]
    public void Should_BeNotTested_When_TheReleaseCountsNoIssue() =>
        Assert.That(ProofRules.VerdictOf([]), Is.EqualTo(ProofVerdict.NOT_TESTED));

    [Test]
    public void Should_BeNotTested_When_EveryIssueIsWithoutACase() =>
        Assert.That(
            ProofRules.VerdictOf([Issue(ProofState.NO_CASES), Issue(ProofState.NO_CASES)]),
            Is.EqualTo(ProofVerdict.NOT_TESTED));

    [TestCase(NotRun)]
    [TestCase(Stale)]
    public void Should_BeNotTested_When_NoCaseHasACountingResult(ReleaseCaseOutcome outcome) =>
        Assert.That(
            ProofRules.VerdictOf([Issue(ProofState.TO_TEST, outcomes: outcome)]), Is.EqualTo(ProofVerdict.NOT_TESTED));

    [Test]
    public void Should_BeReady_When_EveryIssueIsBuiltProvenAndUnblocked() =>
        Assert.That(ProofRules.VerdictOf([Proven(), Proven()]), Is.EqualTo(ProofVerdict.READY));

    [Test]
    public void Should_BeReady_When_TheOnlyOtherIssueIsBuiltAndHasNoCase() =>
        Assert.That(ProofRules.VerdictOf([Proven(), Issue(ProofState.NO_CASES)]), Is.EqualTo(ProofVerdict.READY));

    [Test]
    public void Should_NotBeReady_When_AnIssueWithoutACaseIsNotBuilt() =>
        Assert.That(
            ProofRules.VerdictOf([Proven(), Issue(ProofState.NO_CASES, built: false)]),
            Is.EqualTo(ProofVerdict.NOT_READY));

    [Test]
    public void Should_NotBeReady_When_ABlockedIssueIsAllThatStandsInTheWay() =>
        Assert.That(
            ProofRules.VerdictOf([Issue(ProofState.PROVEN, blocked: true, outcomes: Passed)]),
            Is.EqualTo(ProofVerdict.NOT_READY));

    [Test]
    public void Should_BeNotTested_When_TheOnlyIssueIsBlockedAndHasNoCase() =>
        Assert.That(
            ProofRules.VerdictOf([Issue(ProofState.NO_CASES, blocked: true)]), Is.EqualTo(ProofVerdict.NOT_TESTED));

    [Test]
    public void Should_NotBeReady_When_AnIssueIsFailing() =>
        Assert.That(
            ProofRules.VerdictOf([Proven(), Issue(ProofState.FAILING, outcomes: Failed)]),
            Is.EqualTo(ProofVerdict.NOT_READY));

    [TestCase(NotRun)]
    [TestCase(Stale)]
    [TestCase(Blocked)]
    public void Should_NotBeReady_When_AnIssueIsStillToTest(ReleaseCaseOutcome outcome) =>
        Assert.That(
            ProofRules.VerdictOf([Proven(), Issue(ProofState.TO_TEST, outcomes: outcome)]),
            Is.EqualTo(ProofVerdict.NOT_READY));

    [Test]
    public void Should_CountIssuesByStateAndCasesByOutcome_When_TotalsAreTaken()
    {
        var totals = ProofRules.TotalsOf(
        [
            Issue(ProofState.PROVEN, outcomes: [Passed, Passed]),
            Issue(ProofState.FAILING, blocked: true, outcomes: [Failed, Stale]),
            Issue(ProofState.TO_TEST, built: false, outcomes: [NotRun, Blocked, Passed]),
            Issue(ProofState.TO_TEST, outcomes: [NotRun]),
            Issue(ProofState.NO_CASES, built: false),
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(
                (totals.Issues, totals.Built, totals.Proven, totals.Failing, totals.ToTest, totals.NoCases, totals.Blocked),
                Is.EqualTo((5, 3, 1, 1, 2, 1, 1)));
            Assert.That(
                (totals.Cases.Total, totals.Cases.Passed, totals.Cases.Failed, totals.Cases.BlockedOrSkipped,
                    totals.Cases.NotRun, totals.Cases.Stale),
                Is.EqualTo((8, 3, 1, 1, 2, 1)));
        });
    }

    [Test]
    public void Should_RankWhatIsWrongFirst_When_IssuesAreOrdered() =>
        Assert.That(
            new[] { ProofState.PROVEN, ProofState.NO_CASES, ProofState.TO_TEST, ProofState.FAILING }
                .OrderBy(ProofRules.RankOf),
            Is.EqualTo(new[] { ProofState.FAILING, ProofState.TO_TEST, ProofState.NO_CASES, ProofState.PROVEN }));

    [Test]
    public void Should_SumTheEstimates_When_EveryCaseHasOne() =>
        Assert.That(ProofRules.EstimatedSecOf([60, 30]), Is.EqualTo(90));

    [Test]
    public void Should_GiveNoEstimate_When_OneCaseHasNone() =>
        Assert.That(ProofRules.EstimatedSecOf([60, null]), Is.Null);

    [Test]
    public void Should_GiveNoEstimate_When_ThereIsNoCase() =>
        Assert.That(ProofRules.EstimatedSecOf([]), Is.Null);

    private static readonly Guid FirstCase = new(1, 0, 0, new byte[8]);

    private static readonly Guid SecondCase = new(2, 0, 0, new byte[8]);

    private static UnfinishedRun Run(string key, params Guid[] cases) => new(Guid.Empty, key, cases.ToHashSet());

    [TestCase(NotRun)]
    [TestCase(Stale)]
    [TestCase(Blocked)]
    [TestCase(Failed)]
    public void Should_TakeTheNewestRunHoldingWhatIsLeft_When_AnotherCaseHasPassed(ReleaseCaseOutcome left) =>
        Assert.That(
            ProofRules.OpenRunOf(
                [Run("TR-3", FirstCase), Run("TR-2", SecondCase), Run("TR-1", FirstCase, SecondCase)],
                [(FirstCase, Passed), (SecondCase, left)])?.RunKey,
            Is.EqualTo("TR-2"));

    [Test]
    public void Should_TakeNoRun_When_NoneHoldsEveryCaseLeftToRun() =>
        Assert.That(
            ProofRules.OpenRunOf(
                [Run("TR-2", FirstCase), Run("TR-1", SecondCase)], [(FirstCase, NotRun), (SecondCase, NotRun)]),
            Is.Null);

    [Test]
    public void Should_TakeTheNewestRunHoldingEveryLinkedCase_When_NoCaseIsLeftToRun() =>
        Assert.That(
            ProofRules.OpenRunOf(
                [Run("TR-3", FirstCase), Run("TR-2", FirstCase, SecondCase), Run("TR-1", FirstCase, SecondCase)],
                [(FirstCase, Passed), (SecondCase, Passed)])?.RunKey,
            Is.EqualTo("TR-2"));

    [Test]
    public void Should_TakeNoRun_When_TheIssueHasNoCase() =>
        Assert.That(ProofRules.OpenRunOf([Run("TR-1", FirstCase)], []), Is.Null);

    [Test]
    public void Should_TakeTheNewestRunHoldingEveryCase_When_SeveralAreUnfinished()
    {
        Guid first = new(1, 0, 0, new byte[8]), second = new(2, 0, 0, new byte[8]);
        UnfinishedRun[] runs =
        [
            new(Guid.Empty, "TR-3", new HashSet<Guid> { first }),
            new(Guid.Empty, "TR-2", new HashSet<Guid> { first, second }),
            new(Guid.Empty, "TR-1", new HashSet<Guid> { first, second }),
        ];

        Assert.That(CaseResultRules.HoldingAll(runs, [first, second])?.RunKey, Is.EqualTo("TR-2"));
    }

    [Test]
    public void Should_TakeNoRun_When_ThereIsNoCaseToHold() =>
        Assert.That(CaseResultRules.HoldingAll([new(Guid.Empty, "TR-1", new HashSet<Guid>())], []), Is.Null);
}
