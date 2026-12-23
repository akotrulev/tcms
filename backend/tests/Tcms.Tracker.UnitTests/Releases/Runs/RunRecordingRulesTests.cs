using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Runs;

namespace Tcms.Tracker.UnitTests.Releases.Runs;

/// <summary>
/// Plan 045 §2: what a finished run records and what it holds, a case per row of the recording table, and when a held outcome
/// stops waiting.
/// </summary>
[TestFixture]
public sealed class RunRecordingRulesTests
{
    private static readonly DateTime Finished = new(2026, 12, 23, 9, 0, 0, DateTimeKind.Utc);

    private static StandingVerdict Person(TestVerdictResult result, CheckedSurface? surface = CheckedSurface.SCREEN) =>
        new(result, false, surface);

    private static StandingVerdict Run(TestVerdictResult result, CheckedSurface? surface) => new(result, true, surface);

    private static RecordingFacts Facts(
        RunIssueResult result = RunIssueResult.PASS,
        CheckedSurface? surface = CheckedSurface.SCREEN,
        IssueTestState state = IssueTestState.TO_TEST,
        StandingVerdict? latest = null,
        bool mustTest = false,
        bool hasScreen = true,
        bool earlierFailureWaits = false) =>
        new(result, surface, state, latest, mustTest, hasScreen, earlierFailureWaits);

    [TestCase(RunIssueResult.PASS)]
    [TestCase(RunIssueResult.NOT_TESTED)]
    public void Should_WaitBesideTheEarlierFailure_When_OneStillWaits(RunIssueResult result) =>
        Assert.That(
            RunRecordingRules.Of(Facts(result, mustTest: true, earlierFailureWaits: true)),
            Is.EqualTo(Recording.Wait(RunWaitingReason.EARLIER_FAILURE)));

    [Test]
    public void Should_WaitAsAFailure_When_ItFailsAgainWhileAnEarlierOneWaits() =>
        Assert.That(
            RunRecordingRules.Of(Facts(RunIssueResult.FAIL, earlierFailureWaits: true)),
            Is.EqualTo(Recording.Wait(RunWaitingReason.FAILED)));

    private static IEnumerable<TestCaseData> AlreadyRead()
    {
        yield return new TestCaseData(Facts(
            surface: CheckedSurface.API_ONLY, state: IssueTestState.PASSED, latest: Person(TestVerdictResult.PASS),
            mustTest: true)).SetArgDisplayNames("a person's pass, on another surface");
        yield return new TestCaseData(Facts(
            state: IssueTestState.PASSED, latest: Run(TestVerdictResult.PASS, CheckedSurface.SCREEN)))
            .SetArgDisplayNames("a run's pass on the same surface");
        yield return new TestCaseData(Facts(
            RunIssueResult.FAIL, state: IssueTestState.FAILED, latest: Person(TestVerdictResult.FAIL)))
            .SetArgDisplayNames("a person's failure");
        yield return new TestCaseData(Facts(
            RunIssueResult.NOT_TESTED, null, IssueTestState.NOT_TESTED, Run(TestVerdictResult.NOT_TESTED, null)))
            .SetArgDisplayNames("a run's not tested");
        yield return new TestCaseData(Facts(
            RunIssueResult.NOT_TESTED, null, IssueTestState.PASSED, Person(TestVerdictResult.PASS), mustTest: true))
            .SetArgDisplayNames("not tested over a verdict");
        yield return new TestCaseData(Facts(
            RunIssueResult.NOT_TESTED, null, IssueTestState.RETEST, Person(TestVerdictResult.FAIL)))
            .SetArgDisplayNames("not tested over a failure ready to re-test");
    }

    [TestCaseSource(nameof(AlreadyRead))]
    public void Should_RecordAndHoldNothing_When_TheVerdictStands(object facts) =>
        Assert.That(RunRecordingRules.Of((RecordingFacts)facts), Is.EqualTo(Recording.Nothing));

    [Test]
    public void Should_RecordAgain_When_ARunsPassLookedAtAnotherSurface() =>
        Assert.That(
            RunRecordingRules.Of(Facts(
                state: IssueTestState.PASSED, latest: Run(TestVerdictResult.PASS, CheckedSurface.API_ONLY))),
            Is.EqualTo(Recording.Record));

    [TestCase(RunIssueResult.PASS)]
    [TestCase(RunIssueResult.FAIL)]
    [TestCase(RunIssueResult.NOT_TESTED)]
    public void Should_WaitForAScreenCheck_When_AMustTestIssueHasAScreen(RunIssueResult result) =>
        Assert.That(
            RunRecordingRules.Of(Facts(result, mustTest: true)),
            Is.EqualTo(Recording.Wait(RunWaitingReason.MUST_TEST_SCREEN)));

    [Test]
    public void Should_RecordAMustTestPass_When_NoScreenShowsIt() =>
        Assert.That(RunRecordingRules.Of(Facts(mustTest: true, hasScreen: false)), Is.EqualTo(Recording.Record));

    [Test]
    public void Should_NeverRecordAFailure_When_NothingElseHoldsIt() =>
        Assert.That(
            RunRecordingRules.Of(Facts(RunIssueResult.FAIL)), Is.EqualTo(Recording.Wait(RunWaitingReason.FAILED)));

    [Test]
    public void Should_WaitForAScreenRetest_When_AFailureSeenOnScreenIsRetestedThroughTheApi() =>
        Assert.That(
            RunRecordingRules.Of(Facts(
                surface: CheckedSurface.API_ONLY, state: IssueTestState.RETEST, latest: Person(TestVerdictResult.FAIL))),
            Is.EqualTo(Recording.Wait(RunWaitingReason.SCREEN_RETEST)));

    [TestCase(CheckedSurface.SCREEN, CheckedSurface.SCREEN)]
    [TestCase(CheckedSurface.API_ONLY, CheckedSurface.API_ONLY)]
    [TestCase(CheckedSurface.API_ONLY, CheckedSurface.SCREEN)]
    [TestCase(CheckedSurface.SCREEN, CheckedSurface.EVIDENCE)]
    public void Should_RecordTheRetest_When_ItLooksAtNoLessThanTheFailureDid(
        CheckedSurface failure, CheckedSurface retest) =>
        Assert.That(
            RunRecordingRules.Of(Facts(
                surface: retest, state: IssueTestState.RETEST, latest: Person(TestVerdictResult.FAIL, failure))),
            Is.EqualTo(Recording.Record));

    [TestCase(TestVerdictResult.FAIL, IssueTestState.FAILED)]
    [TestCase(TestVerdictResult.NOT_TESTED, IssueTestState.NOT_TESTED)]
    public void Should_WaitForThePerson_When_APassIsAgainstTheirVerdict(TestVerdictResult theirs, IssueTestState state) =>
        Assert.That(
            RunRecordingRules.Of(Facts(state: state, latest: Person(theirs))),
            Is.EqualTo(Recording.Wait(RunWaitingReason.PERSON_VERDICT)));

    [Test]
    public void Should_RecordThePass_When_TheVerdictItDiffersFromIsARuns() =>
        Assert.That(
            RunRecordingRules.Of(Facts(
                state: IssueTestState.NOT_TESTED, latest: Run(TestVerdictResult.NOT_TESTED, null))),
            Is.EqualTo(Recording.Record));

    [TestCase(RunIssueResult.PASS)]
    [TestCase(RunIssueResult.NOT_TESTED)]
    public void Should_Record_When_TheVerdictWasCleared(RunIssueResult result) =>
        Assert.That(
            RunRecordingRules.Of(Facts(result, latest: Person(TestVerdictResult.CLEARED, null))),
            Is.EqualTo(Recording.Record));

    private static ReportedRun Reported(
        int minutesLater, RunIssueResult result, RunWaitingReason? waiting = null) =>
        new(Finished.AddMinutes(minutesLater), result, waiting);

    [Test]
    public void Should_StillWait_When_AHeldFailureHasNoAnswer() =>
        Assert.That(
            RunRecordingRules.EarlierFailureWaits([Reported(0, RunIssueResult.FAIL, RunWaitingReason.FAILED)], null),
            Is.True);

    [Test]
    public void Should_StillWait_When_TheOnlyAnswerIsAsOldAsTheRun() =>
        Assert.That(
            RunRecordingRules.EarlierFailureWaits(
                [Reported(0, RunIssueResult.FAIL, RunWaitingReason.MUST_TEST_SCREEN)], Finished),
            Is.True);

    [TestCase(RunIssueResult.FAIL, RunWaitingReason.FAILED, 1)]
    [TestCase(RunIssueResult.FAIL, null, null)]
    [TestCase(RunIssueResult.PASS, RunWaitingReason.PERSON_VERDICT, null)]
    public void Should_HaveNoFailureWaiting_When_ItWasAnsweredNotHeldOrNotAFailure(
        RunIssueResult result, RunWaitingReason? waiting, int? answeredMinutesLater) =>
        Assert.That(
            RunRecordingRules.EarlierFailureWaits(
                [Reported(0, result, waiting)],
                answeredMinutesLater is { } minutes ? Finished.AddMinutes(minutes) : null),
            Is.False);

    [TestCase(RunIssueResult.PASS, RunIssueResult.PASS, true)]
    [TestCase(RunIssueResult.PASS, RunIssueResult.FAIL, true)]
    [TestCase(RunIssueResult.PASS, RunIssueResult.NOT_TESTED, false)]
    [TestCase(RunIssueResult.NOT_TESTED, RunIssueResult.PASS, true)]
    [TestCase(RunIssueResult.FAIL, RunIssueResult.PASS, false)]
    [TestCase(RunIssueResult.FAIL, RunIssueResult.NOT_TESTED, false)]
    [TestCase(RunIssueResult.FAIL, RunIssueResult.FAIL, true)]
    public void Should_EndAWaitOnlyOnADecidingRun_When_ANewerOneReports(
        RunIssueResult held, RunIssueResult newer, bool resolved)
    {
        var run = Reported(0, held, RunWaitingReason.PERSON_VERDICT);

        Assert.That(RunRecordingRules.IsResolved(run, [run, Reported(1, newer)], null), Is.EqualTo(resolved));
    }

    [Test]
    public void Should_StillWait_When_TheOtherRunIsOlder()
    {
        var run = Reported(1, RunIssueResult.PASS, RunWaitingReason.PERSON_VERDICT);

        Assert.That(RunRecordingRules.IsResolved(run, [Reported(0, RunIssueResult.PASS), run], null), Is.False);
    }

    [Test]
    public void Should_EndAWait_When_APersonAnswersAfterTheRunFinished()
    {
        var run = Reported(0, RunIssueResult.FAIL, RunWaitingReason.FAILED);

        Assert.That(RunRecordingRules.IsResolved(run, [run], Finished.AddSeconds(1)), Is.True);
    }

    [Test]
    public void Should_HaveNothingToResolve_When_TheOutcomeWasNotHeld() =>
        Assert.That(
            RunRecordingRules.IsResolved(Reported(0, RunIssueResult.PASS), [], Finished.AddSeconds(1)), Is.False);
}
