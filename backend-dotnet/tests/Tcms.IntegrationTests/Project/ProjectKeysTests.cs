using Tcms.IntegrationTests.Harness;
using Tcms.Project;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// The per-project issue-key allocator, <see cref="IProjectKeys"/>, against Postgres with RLS in force: the first
/// allocation is <c>PREFIX-1</c> with the prefix from <c>project.key</c>; a range is reserved whole and the next caller
/// starts after it; two projects of one company number independently; a missing counter row and another company's
/// project are one refusal naming the repair; a count below one is a caller error. Ported from
/// <c>backend/src/test/java/com/tcms/project/ProjectKeysTest.java</c>.
/// </summary>
/// <remarks>
/// DotnetOnly: it drives the allocator inside the host (<see cref="ProjectKeysFlow"/>), as the Java autowired
/// <c>ProjectKeys</c>. Each project gets the defaults every creation path seeds, the counter among them. The test that
/// deletes a counter registers it, and TearDown puts it back through the seed function (idempotent), because
/// <see cref="ProjectKeyCounterSweepTests"/> reads every project of the run's database. The fixture is
/// <c>[NonParallelizable]</c> so that sweep never runs while a counter is missing.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
[NonParallelizable]
public sealed class ProjectKeysTests : DotnetOnlyTest
{
    private readonly List<(Guid CompanyId, Guid ProjectId)> countersToRestore = [];

    private ProjectKeysFlow Keys => new(App);

    [TearDown]
    public async Task RestoreDeletedCounters()
    {
        foreach (var (companyId, projectId) in countersToRestore)
        {
            await Seed.ProjectDefaultsAsync(companyId, projectId, Cancellation);
        }

        countersToRestore.Clear();
    }

    [Test]
    public async Task Should_StartAtOneWithTheProjectKeyAsPrefix_When_TheFirstKeyIsAllocated()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.ProjectWithDefaultsAsync(company, "ACME", Cancellation);

        var allocation = await Keys.AllocateAsync(company, project, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(allocation.Prefix, Is.EqualTo("ACME"));
            Assert.That(allocation.FirstValue, Is.EqualTo(1L));
            Assert.That(allocation.KeyAt(0), Is.EqualTo("ACME-1"));
        });
    }

    [Test]
    public async Task Should_ReserveTheRangeWholeAndStartTheNextAfterIt_When_FiveHundredAreAllocated()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.ProjectWithDefaultsAsync(company, "OLB", Cancellation);

        var bulk = await Keys.AllocateAsync(company, project, 500, Cancellation);
        var next = await Keys.AllocateAsync(company, project, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(bulk.KeyAt(0), Is.EqualTo("OLB-1"));
            Assert.That(bulk.KeyAt(499), Is.EqualTo("OLB-500"));
            Assert.That(next.KeyAt(0), Is.EqualTo("OLB-501"));
        });
    }

    [Test]
    public async Task Should_NumberIndependently_When_TwoProjectsShareACompany()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var first = await Seed.ProjectWithDefaultsAsync(company, "AAA", Cancellation);
        var second = await Seed.ProjectWithDefaultsAsync(company, "BBB", Cancellation);

        var fromFirst = await Keys.AllocateAsync(company, first, 3, Cancellation);
        var fromSecond = await Keys.AllocateAsync(company, second, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(fromFirst.KeyAt(2), Is.EqualTo("AAA-3"));
            Assert.That(fromSecond.KeyAt(0), Is.EqualTo("BBB-1"));
        });
    }

    [Test]
    public async Task Should_RefuseNamingTheRepair_When_TheCounterRowIsMissing()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.ProjectWithDefaultsAsync(company, "GAP", Cancellation);
        countersToRestore.Add((company, project));
        var deleted = await Seed.DeleteProjectKeyCounterAsync(company, project, Cancellation);
        Assert.That(deleted, Is.EqualTo(1L), "the row existed, so the refusal below is not vacuous");

        var refusal = Assert.ThrowsAsync<InvalidOperationException>(() => Keys.AllocateAsync(company, project, 1, Cancellation));

        Assert.Multiple(() =>
        {
            Assert.That(refusal?.Message, Does.Contain("no issue key counter"));
            Assert.That(refusal?.Message, Does.Contain("tcms_seed_project_defaults"));
        });
    }

    [Test]
    public async Task Should_RefuseAsIfThereWereNoCounter_When_TheProjectIsAnotherCompanys()
    {
        var owner = await Seed.CompanyAsync(Cancellation);
        var theirs = await Seed.ProjectWithDefaultsAsync(owner, "THEIRS", Cancellation);
        var intruder = await Seed.CompanyAsync(Cancellation);

        var refusal = Assert.ThrowsAsync<InvalidOperationException>(() => Keys.AllocateAsync(intruder, theirs, 1, Cancellation));

        Assert.That(refusal?.Message, Does.Contain("no issue key counter"), "RLS and a missing row are one answer");
    }

    [Test]
    public async Task Should_RefuseTheCaller_When_TheCountIsZero()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.ProjectWithDefaultsAsync(company, "ZERO", Cancellation);

        Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Keys.AllocateAsync(company, project, 0, Cancellation));
    }
}
