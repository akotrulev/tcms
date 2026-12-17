using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// The case-health recompute — the read model's first writer, which derives eleven of the signals on <c>case_health</c> and the last result, and mirrors
/// the documentation links. Ported from <c>backend/src/test/java/com/tcms/repository/CaseHealthRecomputeTest.java</c>, one .NET group of tests per Java nested
/// class (<c>Signals_</c>, <c>LastResult_</c>, <c>Automation_</c>, <c>Approval_</c>, <c>Condition_</c>, <c>Mirror_</c>, <c>Linkage_</c>, <c>Owner_</c>, <c>Complete_</c>,
/// <c>Boundary_</c>, <c>Stamp_</c>), a partial class with one file for each family.
/// </summary>
/// <remarks>
/// <para>
/// <c>DotnetOnly</c>: the subject is a service, not an HTTP surface, so the fixture drives <c>ICaseHealthRecompute</c> and the six fact sources of
/// <c>Tcms.Repository.Health</c> through <see cref="CaseHealthFlow"/>, one DI scope per call with the company entered. They are <c>Pending*</c> until B8, so every test is
/// red on <c>NotImplementedException("B8")</c> and nothing else; the thresholds are reached through <see cref="CaseHealthBinding"/> for the same reason (plan 025 D32).
/// </para>
/// <para>
/// The failures the Java class exists to catch all look like data: an unrecorded execution counted as one, the wrong execution winning, a result counted as evidence
/// about the wrong thing, the job asserting signals it did not compute (each statement owns its columns of one shared row), a signal derived from a table the job rewrote
/// a statement earlier, a write across companies, a soft-deleted case given a row. Every assertion names every signal the case raises — <c>unlinked</c> fires on nearly
/// every case, <c>incomplete</c> on every approved one — because an assertion that filtered a sibling out would pass against an implementation raising it wrongly, and the
/// order is the Java test's <c>SIGNAL_COLUMNS</c>.
/// </para>
/// <para>
/// Each test seeds two new companies (<see cref="CaseHealthSeeder"/>) where the Java reused two and deleted their rows before each test, so a test that withdraws a link
/// or re-invites a colleague leaves nothing behind. The signal windows are the Java defaults (90 and 14 days); the world is dated from the target's clock.
/// </para>
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed partial class CaseHealthRecomputeTests : DotnetOnlyTest
{
    private CaseHealthWorld world = null!;
    private CaseHealthFlow flow = null!;
    private CaseHealthProbe health = null!;

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        world = await new CaseHealthSeeder(Seed, Postgres.OwnerConnectionString, Ids).SeedAsync(SuiteSetup.Current.Now(), Cancellation);
        flow = new CaseHealthFlow(App);
        health = new CaseHealthProbe(Postgres.OwnerConnectionString);
    }

    [Test]
    public void Thresholds_Should_BeNinetyAndFourteenDays_When_NothingIsConfigured()
    {
        var thresholds = CaseHealthBinding.Thresholds(App.Services);

        Assert.Multiple(() =>
        {
            Assert.That(thresholds.LongUnexecuted, Is.EqualTo(TimeSpan.FromDays(90)), "tcms.case-health.long-unexecuted defaults to P90D");
            Assert.That(thresholds.StaleAutomation, Is.EqualTo(TimeSpan.FromDays(14)), "tcms.case-health.stale-automation defaults to P14D, one cutoff for both halves of the drift pair");
        });
    }

    [Test]
    public async Task Signals_Should_RaiseNeverExecutedAndUnlinked_When_ACaseHasNoExecutionRowAtAll()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.SignalsAsync(world.Acme, world.Case("never"), Cancellation), Is.EqualTo(new[] { "never_executed", "unlinked" }));
    }

    [Test]
    public async Task Signals_Should_StillRaiseNeverExecuted_When_TheOnlyExecutionHasNoResult()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("planned"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "an execution with status_id NULL is work outstanding, not history: creating a run writes one per case, so planning work would otherwise mark it done");
    }

    [Test]
    public async Task Signals_Should_RaiseOnlyUnlinked_When_TheCaseWasRecordedRecently()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.SignalsAsync(world.Acme, world.Case("recent"), Cancellation), Is.EqualTo(new[] { "unlinked" }));
    }

    [Test]
    public async Task Signals_Should_RaiseLongUnexecutedNotNever_When_TheCaseWasLastRecordedOutsideTheWindow()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("ancient"), Cancellation),
            Is.EqualTo(new[] { "long_unexecuted", "unlinked" }),
            "a case that has been run is not one that never has: the panel would show it under two headings");
    }

    [Test]
    public async Task Signals_Should_LetTheNewestResultDecide_When_ACaseWasRecordedLongAgoAndAgainRecently()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("revisited"), Cancellation),
            Is.EqualTo(new[] { "unlinked" }),
            "executed 120 days ago and 10 days ago: anything but the newest reports the case somebody is looking after as stale");
    }

    [Test]
    public async Task Signals_Should_GiveNoRow_When_TheCaseIsSoftDeleted()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.HasRowAsync(world.Acme, world.Case("removed"), Cancellation),
            Is.False,
            "a deleted case is absent from every dashboard count; a health row for it would be a signal with nothing to navigate to");
    }
}
