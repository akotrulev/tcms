using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Runbooks;
using Tcms.Tracker.Releases.Runs;

namespace Tcms.Tracker.UnitTests.Releases.Runs;

/// <summary>Plan 045 §2: what one finished run found for one issue, a case per row of the outcome table.</summary>
[TestFixture]
public sealed class RunOutcomeRulesTests
{
    private const string First = "A refund above 500 needs a second approver.";
    private const string Second = "A late refund is refused.";

    private static SheetFacts Sheet(bool evidenceOnly = false, bool noScreen = false, params string[] checks) =>
        new([.. checks.Select(text => new CheckLine(text, text))], evidenceOnly, noScreen);

    private static SheetFacts TwoChecks() => Sheet(checks: [First, Second]);

    private static CarryingResult Passed(string key, RunSurface surface, params string[] checks) =>
        new(key, RunResultOutcome.PASSED, surface, checks.ToHashSet());

    private static CarryingResult Failed(string key, RunSurface surface) =>
        new(key, RunResultOutcome.FAILED, surface, new HashSet<string>());

    private static CarryingResult NotRun(string key, params string[] checks) =>
        new(key, RunResultOutcome.NOT_RUN, null, checks.ToHashSet());

    private static NamedIssue Named(RunIssueResult? result, string? note = null) => new(result, note);

    private static (RunIssueResult, CheckedSurface?, string?) Read(IssueOutcome outcome) =>
        (outcome.Result, outcome.Checked, outcome.Note);

    [TestCase(RunSurface.SCREEN, CheckedSurface.SCREEN)]
    [TestCase(RunSurface.API_ONLY, CheckedSurface.API_ONLY)]
    public void Should_FailOnTheSurfaceOfTheFailedTest_When_AnyCarryingTestFailed(RunSurface failed, CheckedSurface read)
    {
        var outcome = RunOutcomeRules.Of(
            TwoChecks(), [Passed("T1", RunSurface.SCREEN, First), Failed("T2", failed)], null);

        Assert.That(Read(outcome), Is.EqualTo((RunIssueResult.FAIL, (CheckedSurface?)read, (string?)null)));
    }

    [Test]
    public void Should_FailTheIssue_When_ATestFailedOnAnEvidenceOnlyIssueNamedPassed()
    {
        var outcome = RunOutcomeRules.Of(
            Sheet(evidenceOnly: true), [Failed("T1", RunSurface.SCREEN)], Named(RunIssueResult.PASS, "CI 1"));

        Assert.That(outcome.Result, Is.EqualTo(RunIssueResult.FAIL));
    }

    [TestCase(RunIssueResult.PASS)]
    [TestCase(RunIssueResult.FAIL)]
    public void Should_TakeTheNamedResultAsEvidence_When_TheIssueIsEvidenceOnly(RunIssueResult named)
    {
        var outcome = RunOutcomeRules.Of(Sheet(evidenceOnly: true), [], Named(named, "CI run 4812"));

        Assert.That(Read(outcome), Is.EqualTo((named, (CheckedSurface?)CheckedSurface.EVIDENCE, "CI run 4812")));
    }

    private static IEnumerable<NamedIssue?> NoProof() =>
        [null, Named(null), Named(RunIssueResult.NOT_TESTED, "no sandbox")];

    [TestCaseSource(nameof(NoProof))]
    public void Should_NeverPassAnEvidenceOnlyIssue_When_NoOutcomeWasGivenForIt(object? named)
    {
        var outcome = RunOutcomeRules.Of(
            Sheet(evidenceOnly: true), [Passed("T1", RunSurface.SCREEN)], (NamedIssue?)named);

        Assert.That((outcome.Result, outcome.Checked), Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null)));
    }

    [Test]
    public void Should_ReadNoSheet_When_TheIssueHasNoEntryThoughItsTestPassed()
    {
        var outcome = RunOutcomeRules.Of(null, [Passed("T1", RunSurface.SCREEN)], null);

        Assert.That(Read(outcome), Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null, "no sheet")));
    }

    [TestCase(RunSurface.API_ONLY, RunSurface.API_ONLY, CheckedSurface.API_ONLY)]
    [TestCase(RunSurface.API_ONLY, RunSurface.SCREEN, CheckedSurface.SCREEN)]
    public void Should_Pass_When_EveryCheckIsCarriedByAPassedTest(RunSurface one, RunSurface other, CheckedSurface read)
    {
        var outcome = RunOutcomeRules.Of(TwoChecks(), [Passed("T1", one, First), Passed("T2", other, Second)], null);

        Assert.That(Read(outcome), Is.EqualTo((RunIssueResult.PASS, (CheckedSurface?)read, (string?)null)));
    }

    [Test]
    public void Should_ListEveryCheck_When_TheOnlyPassedTestCarriesTheIssueAsAWhole()
    {
        var outcome = RunOutcomeRules.Of(TwoChecks(), [Passed("T1", RunSurface.SCREEN)], null);

        Assert.That(outcome.NotRun, Is.EqualTo(new[] { First, Second }));
    }

    [Test]
    public void Should_ListTheUncoveredChecksThenTheTestsNotRun_When_APartWasLeftOut()
    {
        var outcome = RunOutcomeRules.Of(TwoChecks(), [Passed("T1", RunSurface.SCREEN, First), NotRun("T2", Second)], null);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Result, Is.EqualTo(RunIssueResult.NOT_TESTED));
            Assert.That(outcome.Checked, Is.Null);
            Assert.That(outcome.NotRun, Is.EqualTo(new[] { Second, "T2" }));
        });
    }

    [Test]
    public void Should_NotPass_When_EveryCheckIsCoveredButACarryingTestWasNotRun()
    {
        var outcome = RunOutcomeRules.Of(
            TwoChecks(), [Passed("T1", RunSurface.SCREEN, First, Second), NotRun("T2", First)], null);

        Assert.That((outcome.Result, string.Join(',', outcome.NotRun)), Is.EqualTo((RunIssueResult.NOT_TESTED, "T2")));
    }

    [Test]
    public void Should_Pass_When_AnEntryWithNoCheckLinesHasAPassedCarrier() =>
        Assert.That(
            RunOutcomeRules.Of(Sheet(), [Passed("T9", RunSurface.SCREEN)], null).Result,
            Is.EqualTo(RunIssueResult.PASS));

    [Test]
    public void Should_NotPass_When_NothingPassedForAnEntryWithNoCheckLines() =>
        Assert.That(
            RunOutcomeRules.Of(Sheet(), [], Named(RunIssueResult.NOT_TESTED)).Result,
            Is.EqualTo(RunIssueResult.NOT_TESTED));

    [Test]
    public void Should_TakeTheTestersWord_When_APassingIssueIsNamedNotTested()
    {
        var outcome = RunOutcomeRules.Of(
            Sheet(), [Passed("T9", RunSurface.SCREEN)], Named(RunIssueResult.NOT_TESTED, "wrong build"));

        Assert.That(Read(outcome), Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null, "wrong build")));
    }

    [Test]
    public void Should_NeverPassANamedIssue_When_ItsResultIsAbsent()
    {
        var outcome = RunOutcomeRules.Of(Sheet(), [Passed("T9", RunSurface.SCREEN)], Named(null, "see the log"));

        Assert.That(Read(outcome), Is.EqualTo((RunIssueResult.NOT_TESTED, (CheckedSurface?)null, "see the log")));
    }

    [Test]
    public void Should_KeepTheFailure_When_AFailedIssueIsNamedNotTested() =>
        Assert.That(
            RunOutcomeRules.Of(Sheet(), [Failed("T9", RunSurface.SCREEN)], Named(RunIssueResult.NOT_TESTED)).Result,
            Is.EqualTo(RunIssueResult.FAIL));

    [TestCase(false, false, RunSurface.API_ONLY, true)]
    [TestCase(true, false, RunSurface.API_ONLY, false)]
    [TestCase(false, true, RunSurface.API_ONLY, false)]
    [TestCase(true, false, RunSurface.SCREEN, true)]
    [TestCase(false, true, RunSurface.SCREEN, true)]
    public void Should_HaveAScreen_When_TheEntrySaysSoOrATestUsedOne(
        bool evidenceOnly, bool noScreen, RunSurface used, bool hasScreen) =>
        Assert.That(
            RunOutcomeRules.HasScreen(Sheet(evidenceOnly, noScreen), [Passed("T1", used)]), Is.EqualTo(hasScreen));

    [Test]
    public void Should_HaveAScreen_When_TheIssueHasNoEntry() => Assert.That(RunOutcomeRules.HasScreen(null, []), Is.True);

    [TestCase(RunIssueResult.PASS, "CI 1", true, null)]
    [TestCase(RunIssueResult.FAIL, null, true, "note")]
    [TestCase(RunIssueResult.PASS, "CI 1", false, "result")]
    [TestCase(RunIssueResult.NOT_TESTED, null, false, null)]
    [TestCase(null, null, true, null)]
    public void Should_RefuseTheMemberAtFault_When_AnOutcomeIsGivenByHand(
        RunIssueResult? result, string? note, bool evidenceOnly, string? member) =>
        Assert.That(RunOutcomeRules.Refusal(Named(result, note), evidenceOnly)?.Member, Is.EqualTo(member));

    [Test]
    public void Should_SayWhatWasNotRun_When_ANotTestedVerdictHasNoNote() =>
        Assert.That(
            RunOutcomeRules.VerdictNoteOf(new IssueOutcome(RunIssueResult.NOT_TESTED, null, null, [Second, "T2"])),
            Is.EqualTo($"Not run: {Second}; T2"));

    [Test]
    public void Should_StillSayWhy_When_NothingIsListedAsNotRun() =>
        Assert.That(
            RunOutcomeRules.VerdictNoteOf(new IssueOutcome(RunIssueResult.NOT_TESTED, null, null, [])),
            Is.Not.Empty);

    [TestCase(RunIssueResult.NOT_TESTED, "no sheet")]
    [TestCase(RunIssueResult.PASS, "CI run 4812")]
    [TestCase(RunIssueResult.PASS, null)]
    public void Should_RecordTheOutcomesNote_When_ItHasOneOrNeedsNone(RunIssueResult result, string? note) =>
        Assert.That(RunOutcomeRules.VerdictNoteOf(new IssueOutcome(result, null, note, [])), Is.EqualTo(note));
}
