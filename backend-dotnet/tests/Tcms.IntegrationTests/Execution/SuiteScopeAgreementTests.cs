using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// The two implementations of "what is in this suite" must answer the same thing. Ported from
/// <c>backend/src/test/java/com/tcms/execution/SuiteScopeAgreementTest.java</c>.
/// </summary>
/// <remarks>
/// A suite is filed ∪ added ∪ tagged, written twice because <c>execution</c> may not reference <c>repository</c> (plan 028 D8):
/// <c>repository</c>'s <c>SuiteMembership</c> for the tree and the grid, <c>ICaseFacts</c> for plan scope and suite history. They
/// disagree about soft-deleted cases on purpose — history keeps them — and both directions are pinned.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class SuiteScopeAgreementTests : DotnetOnlyTest
{
    private Guid company;
    private Guid project;
    private Guid subject;
    private Guid filed;
    private Guid added;
    private Guid tagged;
    private Guid both;
    private Guid removed;
    private Guid outside;

    private SuiteScopeFlow Scope => new(App);

    [SetUp]
    public async Task SeedASuiteWithThreeArms()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.ProjectAsync(company, "SAAC", Cancellation);
        subject = await Seed.SuiteAsync(company, project, new SuiteRow("TS-1", 1, "Subject", "APPROVED"), Cancellation);
        var elsewhere = await Seed.SuiteAsync(company, project, new SuiteRow("TS-3", 3, "Elsewhere", "APPROVED"), Cancellation);
        filed = await Seed.KeyedCaseAsync(company, project, subject, "TC-1", 1, "Case TC-1", Cancellation);
        added = await Seed.KeyedCaseAsync(company, project, elsewhere, "TC-2", 2, "Case TC-2", Cancellation);
        tagged = await Seed.KeyedCaseAsync(company, project, elsewhere, "TC-3", 3, "Case TC-3", Cancellation);
        both = await Seed.KeyedCaseAsync(company, project, elsewhere, "TC-4", 4, "Case TC-4", Cancellation);
        removed = await Seed.KeyedCaseAsync(company, project, subject, "TC-5", 5, "Case TC-5", Cancellation);
        outside = await Seed.KeyedCaseAsync(company, project, elsewhere, "TC-6", 6, "Case TC-6", Cancellation);
        await Seed.SoftDeleteCaseAsync(company, removed, Cancellation);
        await Seed.SuiteAddedCaseAsync(company, subject, added, Cancellation);
        await Seed.SuiteAddedCaseAsync(company, subject, both, Cancellation);
        await Seed.CaseTagAsync(company, tagged, "smoke", Cancellation);
        await Seed.CaseTagAsync(company, both, "smoke", Cancellation);
        await Seed.SuiteTagRuleAsync(company, subject, "smoke", Cancellation);
    }

    [Test]
    public async Task Should_FindTheSameLiveMembers_When_BothResolveTheSuite()
    {
        var repository = await Scope.ViaRepositoryAsync(company, project, subject, Cancellation);
        var execution = await Scope.ViaExecutionAsync(company, project, subject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(repository, Is.EquivalentTo(new[] { filed, added, tagged, both }), "repository's union");
            Assert.That(execution, Is.SupersetOf(new[] { filed, added, tagged, both }), "execution's seam");
        });
    }

    [Test]
    public async Task Should_CountACaseOnce_When_ItQualifiesThroughTwoArms()
    {
        var repository = await Scope.ViaRepositoryAsync(company, project, subject, Cancellation);
        var execution = await Scope.ViaExecutionAsync(company, project, subject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(execution.Count(id => id == both), Is.EqualTo(1), "execution's seam");
            Assert.That(repository.Count(id => id == both), Is.EqualTo(1), "repository's union");
        });
    }

    [Test]
    public async Task Should_ResolveNoCaseOutsideTheSuite_When_NoArmReachesIt()
    {
        var repository = await Scope.ViaRepositoryAsync(company, project, subject, Cancellation);
        var execution = await Scope.ViaExecutionAsync(company, project, subject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(execution, Does.Not.Contain(outside), "execution's seam");
            Assert.That(repository, Does.Not.Contain(outside), "repository's union");
        });
    }

    [Test]
    public async Task Should_DisagreeAboutADeletedCaseAlone_When_HistoryKeepsItAndTheTreeDoesNot()
    {
        var repository = await Scope.ViaRepositoryAsync(company, project, subject, Cancellation);
        var execution = await Scope.ViaExecutionAsync(company, project, subject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(execution, Does.Contain(removed), "history includes it");
            Assert.That(repository, Does.Not.Contain(removed), "membership does not");
        });
    }
}
