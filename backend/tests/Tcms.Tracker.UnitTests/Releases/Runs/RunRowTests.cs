using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Runbooks;
using Tcms.Tracker.Releases.Runs;
using RunbookRevisionRow = Tcms.Tracker.Persistence.RunbookRevision;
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
}
