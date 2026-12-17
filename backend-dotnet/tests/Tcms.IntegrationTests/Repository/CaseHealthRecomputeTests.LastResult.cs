using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// The last result: the same statement's third output, and the first that is a value rather than a signal. <c>TestCaseSummary.lastResult</c> was declared and
/// served by nothing, so every executed case read "Never run"; what these guard is any version of that silence — a planned run counted as a result, the wrong execution
/// winning (the stale row is the PASSING one, so a wrong pick reports a green case), the five columns drifting apart, a result outliving its execution.
/// </summary>
public sealed partial class CaseHealthRecomputeTests
{
    [Test]
    public async Task LastResult_Should_BeNone_When_ACaseHasNoExecutionRowAtAll()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.LastResultAsync(world.Acme, world.Case("never"), Cancellation), Is.EqualTo(StoredLastResult.None));
    }

    [Test]
    public async Task LastResult_Should_BeNone_When_TheOnlyExecutionIsPlannedAndUnrecorded()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.LastResultAsync(world.Acme, world.Case("planned"), Cancellation),
            Is.EqualTo(StoredLastResult.None),
            "if \"has a row\" were the predicate, planning a run would put a status chip on every case in it");
    }

    [Test]
    public async Task LastResult_Should_CarryTheKindAndTheRelease_When_TheCaseWasExecutedInARelease()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var stored = await health.LastResultAsync(world.Acme, world.Case("inARelease"), Cancellation);

        Assert.That(stored, Is.Not.Null, "every live case gets a row from the recompute");
        Assert.Multiple(() =>
        {
            Assert.That(stored!.Kind, Is.EqualTo("BLOCKED"), "case_status.kind, which is fixed, not the project's own name for the status");
            Assert.That(stored.ReleaseVersion, Is.EqualTo("4.2.0"));
            Assert.That(stored.ConfigurationName, Is.Not.Empty, "every run has exactly one configuration, so a case with a last result always has its name");
            Assert.That(stored.ExecutedAt, Is.Not.Null);
            Assert.That(stored.NeverExecuted, Is.False);
        });
    }

    [Test]
    public async Task LastResult_Should_BeTheNewestExecution_When_TheStaleOneIsThePassingOne()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var stored = await health.LastResultAsync(world.Acme, world.Case("revisited"), Cancellation);

        Assert.That(stored, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(stored!.Kind, Is.EqualTo("FAILED"), "executed 120 days ago PASSED and 10 days ago FAILED: the wrong row reports a green case that is red");
            Assert.That(stored.ReleaseVersion, Is.Null, "null while the object is present: the stale row has a version, so a value here names the row that lost");
            Assert.That(stored.NeverExecuted, Is.False);
        });
    }

    [Test]
    public async Task LastResult_Should_AgreeWithNeverExecutedOnEveryCase_When_TheCompanyIsRecomputed()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var disagreements = await health.LastResultDisagreementsAsync(world.Acme, Cancellation);

        Assert.That(
            disagreements,
            Is.Empty,
            "never_executed must be exactly \"last_executed_at is null\", and the kind and the moment travel together, on every live case in the company: the health chip and "
            + "the Last result cell are inches apart on one grid row");
    }

    [Test]
    public async Task LastResult_Should_BeClearedOnTheNextTick_When_TheExecutionsAreRemoved()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        var before = await health.LastResultAsync(world.Acme, world.Case("recent"), Cancellation);
        await health.RemoveExecutionsAsync(world.Acme, world.Case("recent"), Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(before?.Kind, Is.Not.Null, "the first recompute recorded a result to clear");
        Assert.That(
            await health.LastResultAsync(world.Acme, world.Case("recent"), Cancellation),
            Is.EqualTo(StoredLastResult.None),
            "the ON CONFLICT branch the first recompute never reaches: updating these columns only when non-null leaves a deleted run's verdict on the case for ever");
    }
}
