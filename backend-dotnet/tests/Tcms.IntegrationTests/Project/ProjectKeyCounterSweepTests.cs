using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// The computed check over <c>project_key_sequence</c>, both ways, across every company: no project the seed function
/// ran for (it carries a Default configuration) lacks a counter — a later <c>CREATE OR REPLACE</c> that dropped V2's
/// block — and no counter outlives its project — a cascade that did not fire. Ported from
/// <c>ProjectKeySequenceSchemaTest.noSeededProjectIsWithoutOneAndNoCounterIsOrphaned</c>
/// (<c>backend/src/test/java/com/tcms/tenancy/</c>); the rest of that class is <see cref="ProjectKeyCounterTests"/>.
/// </summary>
/// <remarks>
/// DotnetOnly: only the superuser reads past <c>FORCE ROW LEVEL SECURITY</c> in one connection, and the harness has no
/// superuser connection to compose's Java database. Its own project is seeded through the function first, so the sweep
/// never compares nothing; the population is whatever else the run's database holds, which is the point.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ProjectKeyCounterSweepTests : DotnetOnlyTest
{
    [SetUp]
    public async Task SeedAProjectThroughTheFunction()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.NamedProjectAsync(company, "PKSW", "Pks Sweep Product", Cancellation);
        await Seed.ProjectDefaultsAsync(company, project, Cancellation);
    }

    [Test]
    public async Task Should_PairEveryCounterWithASeededProject_When_SweptBothWays()
    {
        var sweep = new KeyCounterSweep(Connections);

        var withoutCounter = await sweep.SeededProjectsWithoutCounterAsync(Cancellation);
        var orphaned = await sweep.OrphanedCountersAsync(Cancellation);
        var seededProjects = await sweep.SeededProjectCountAsync(Cancellation);
        var counters = await sweep.CounterCountAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(withoutCounter, Is.Empty, "seeded projects with no issue-key counter: the function lost V2's block");
            Assert.That(orphaned, Is.Empty, "counters whose project is gone: the ON DELETE CASCADE was dropped");
            Assert.That(seededProjects, Is.GreaterThan(0L), "the sweep compared something");
            Assert.That(counters, Is.GreaterThan(0L), "an empty counter table is what a skipped backfill looks like");
        });
    }
}
