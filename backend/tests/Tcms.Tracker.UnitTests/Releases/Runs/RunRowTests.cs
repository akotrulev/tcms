using Tcms.Http.Contract;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Releases.Runbooks;
using Tcms.Tracker.Releases.Runs;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using RunbookRevisionRow = Tcms.Tracker.Persistence.RunbookRevision;
using RunbookRunAssumptionRow = Tcms.Tracker.Persistence.RunbookRunAssumption;
using RunbookRunIssueRow = Tcms.Tracker.Persistence.RunbookRunIssue;
using RunbookRunResultRow = Tcms.Tracker.Persistence.RunbookRunResult;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;
using RunbookTestRow = Tcms.Tracker.Persistence.RunbookTest;

namespace Tcms.Tracker.UnitTests.Releases.Runs;

/// <summary>Plan 045: what a run's rows keep and how a read shows them.</summary>
[TestFixture]
public sealed class RunRowTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Release = new("01900000-0000-7000-8000-0000000000a1");
    private static readonly Guid Revision = new("01900000-0000-7000-8000-0000000000c1");
    private static readonly Guid Refund = new("01900000-0000-7000-8000-0000000000d1");
    private static readonly UserRef Nora = new(null, "Nora", "nora@acme.test", new Guid("01900000-0000-7000-8000-0000000000b1"));

    private static RunbookRunRow Run() =>
        RunbookRunRow.Start(
            Guid.Empty, Guid.Empty, Guid.Empty, Release, null, 2, 3, Nora.Id, "Claude Code", "4f2a1c9", "staging", Started);

    private static RunbookRunResultRow Reported(RunResultOutcome outcome, RunSurface? surface)
    {
        var result = RunbookRunResultRow.Of(Guid.Empty, Guid.Empty, Guid.Empty, Refund);
        result.Report(Revision, outcome, surface, "Saw it.", Started);
        return result;
    }

    [Test]
    public void Should_ShowARunningRunAsStarted_When_ItIsRead()
    {
        var shown = RunReader.SummaryOf(Run(), new Dictionary<Guid, UserRef> { [Nora.Id] = Nora });

        Assert.That(
            shown,
            Is.EqualTo(new RunSummary(
                areaId: null, assistant: "Claude Code", build: "4f2a1c9", environment: "staging", finishedAt: null,
                id: Guid.Empty, number: 3, part: 2, startedAt: Started, startedBy: Nora,
                status: RunbookRunStatus.RUNNING)));
    }

    [Test]
    public void Should_StartWithNoDeviations_When_ARunIsStarted() => Assert.That(Run().Deviations, Is.EqualTo("[]"));

    [TestCase(RunResultOutcome.FAILED, RunSurface.API_ONLY)]
    [TestCase(RunResultOutcome.NOT_RUN, null)]
    public void Should_ShowTheResultAsTheRevisionThatRanSaysIt_When_ItIsRead(
        RunResultOutcome outcome, RunSurface? surface)
    {
        var test = RunbookTestRow.Create(
            Refund, Guid.Empty, Guid.Empty, 4, Guid.Empty, stackId: null, everyRun: false, retired: false, Started);
        var text = RunbookRevisionRow.OfTest(
            Revision, Guid.Empty, Guid.Empty, Refund, "Late refund", "Day 31.",
            RevisionColumns.ToJson([new StoredCarry(Refund, "fd8f3dcd8c2aaf51", "A line.")]), "[]", Nora.Id,
            byToken: false, Started);

        var shown = RunReader.ResultOf(
            Reported(outcome, surface), test, text, new Dictionary<Guid, string> { [Refund] = "PAY-1" }, []);

        Assert.Multiple(() =>
        {
            Assert.That((shown.TestId, shown.Key, shown.Title), Is.EqualTo((Refund, "T4", "Late refund")));
            Assert.That((shown.Outcome, shown.Checked, shown.Observed), Is.EqualTo((outcome, surface, "Saw it.")));
            Assert.That((shown.RevisionId, shown.RecordedAt), Is.EqualTo((Revision, Started)));
            Assert.That(shown.Carries, Is.EqualTo(new[] { new CarriedCheck("fd8f3dcd8c2aaf51", "A line.", "PAY-1") }));
        });
    }

    [Test]
    public void Should_KeepWhatTheFinishSaid_When_ARunIsFinished()
    {
        var run = Run();

        run.Finish(RunColumns.ToJson([new RunDeviation("T4 not run", "no card")]), "two refunds", Started);

        Assert.Multiple(() =>
        {
            Assert.That((run.Status, run.FinishedAt), Is.EqualTo(("FINISHED", (DateTime?)Started.UtcDateTime)));
            Assert.That(run.LeftBehind, Is.EqualTo("two refunds"));
            Assert.That(
                RunColumns.Deviations(run.Deviations), Is.EqualTo(new[] { new RunDeviation("T4 not run", "no card") }));
        });
    }

    [Test]
    public void Should_KeepTheOutcomeAsItWasAtTheFinish_When_AnIssuesRowIsWritten()
    {
        var outcome = new IssueOutcome(RunIssueResult.NOT_TESTED, null, "no sandbox", ["A late refund is refused.", "T2"]);

        var row = RunbookRunIssueRow.Of(Guid.Empty, Guid.Empty, Guid.Empty, Refund, outcome, RunWaitingReason.MUST_TEST_SCREEN, null);

        Assert.Multiple(() =>
        {
            Assert.That((row.Result, row.Checked, row.Note), Is.EqualTo(("NOT_TESTED", (string?)null, "no sandbox")));
            Assert.That((row.Waiting, row.CheckId), Is.EqualTo(("MUST_TEST_SCREEN", (Guid?)null)));
            Assert.That(RunColumns.NotRun(row.NotRun), Is.EqualTo(new[] { "A late refund is refused.", "T2" }));
        });
    }

    [Test]
    public void Should_ReplaceWhoAndTheCorrection_When_AnAssumptionIsConfirmedAgain()
    {
        var assumption = RunbookRunAssumptionRow.Of(
            Guid.Empty, Guid.Empty, Guid.Empty, null, new AssumptionContent(null, "Which browser?", "Chrome", null));
        assumption.Confirm(Refund, "Firefox.", Started);

        assumption.Confirm(Nora.Id, null, Started.AddMinutes(1));

        Assert.That(
            (assumption.ConfirmedBy, assumption.ConfirmedAt, assumption.Correction),
            Is.EqualTo(((Guid?)Nora.Id, (DateTime?)Started.AddMinutes(1).UtcDateTime, (string?)null)));
    }

    [Test]
    public void Should_NameTheRunAndWhoWroteTheVerdict_When_ACheckComesFromARun()
    {
        var check = ReleaseCheckRow.Verdict(
            Guid.Empty, Guid.Empty, Release, Refund,
            new RecordedVerdict(TestVerdictResult.PASS, CheckedSurface.SCREEN, null), null, Nora.Id, Started);

        check.NameRun(Revision, byRun: true);

        Assert.That((check.RunId, check.ByRun), Is.EqualTo(((Guid?)Revision, true)));
    }

    [Test]
    public void Should_FailLoudly_When_AColumnDoesNotHoldTheModulesShape() =>
        Assert.That(() => RunColumns.NotRun("{"), Throws.InvalidOperationException);
}
