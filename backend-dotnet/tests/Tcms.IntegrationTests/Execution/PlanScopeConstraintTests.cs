using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>ck_plan_scope_target</c>, asserted against the database itself. Ported from
/// <c>backend/src/test/java/com/tcms/execution/PlanScopeConstraintTest.java</c>.
/// </summary>
/// <remarks>
/// Every violation the constraint prevents reads as ordinary data: a line naming two targets, or none, expands to some cases
/// or to no case and throws nowhere. The rule is <em>at most one target, and a targetless row must name a section</em> (the
/// empty section), not exactly one of three. The statements are raw SQL past any entity guard; the Java sent them as the
/// application role, this one as <c>tcms_owner</c> with the company set, which the CHECK binds alike.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class PlanScopeConstraintTests : DotnetOnlyTest
{
    private const string Constraint = "ck_plan_scope_target";

    private Guid company;
    private Guid plan;
    private Guid suite;
    private Guid testCase;

    private PlanProbe Rows => new(Postgres.OwnerConnectionString);

    private static IEnumerable<TestCaseData> TwoTargetsOrMore()
    {
        yield return Arms("suite and case", (suite, testCase) => new PlanScopeRow(suite, testCase));
        yield return Arms("suite and tag", (suite, _) => new PlanScopeRow(SuiteId: suite, Tag: "smoke"));
        yield return Arms("case and tag", (_, testCase) => new PlanScopeRow(CaseId: testCase, Tag: "smoke"));
        yield return Arms("all three", (suite, testCase) => new PlanScopeRow(suite, testCase, "smoke"));
    }

    private static TestCaseData Arms(string name, Func<Guid, Guid, PlanScopeRow> rowOf) => new TestCaseData(rowOf).SetArgDisplayNames(name);

    [SetUp]
    public async Task SeedAPlan()
    {
        company = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.ProjectAsync(company, "SCAC", Cancellation);
        suite = await Seed.SuiteAsync(company, project, Cancellation);
        testCase = await Seed.CaseAsync(company, project, suite, "A case", Cancellation);
        plan = await Seed.PlanAsync(company, project, new PlanRow("TP-1", 1, "Release 1"), Cancellation);
    }

    [Test]
    public async Task Should_AcceptARow_When_ExactlyOneArmIsSet()
    {
        await Seed.PlanScopeItemAsync(company, plan, new PlanScopeRow(SuiteId: suite), Cancellation);
        await Seed.PlanScopeItemAsync(company, plan, new PlanScopeRow(CaseId: testCase), Cancellation);
        await Seed.PlanScopeItemAsync(company, plan, new PlanScopeRow(Tag: "smoke"), Cancellation);

        Assert.That(await Rows.ScopeItemCountAsync(company, plan, Cancellation), Is.EqualTo(3L));
    }

    [TestCaseSource(nameof(TwoTargetsOrMore))]
    public void Should_RefuseARow_When_ItNamesTwoTargetsOrMore(Func<Guid, Guid, PlanScopeRow> rowOf)
    {
        var refused = Assert.ThrowsAsync<PostgresException>(() => Seed.PlanScopeItemAsync(company, plan, rowOf(suite, testCase), Cancellation));

        Assert.That(refused.ConstraintName, Is.EqualTo(Constraint));
    }

    [Test]
    public void Should_RefuseARow_When_ItNamesNothingAndNoSection()
    {
        var refused = Assert.ThrowsAsync<PostgresException>(() => Seed.PlanScopeItemAsync(company, plan, new PlanScopeRow(), Cancellation));

        Assert.That(refused.ConstraintName, Is.EqualTo(Constraint));
    }

    [Test]
    public async Task Should_AcceptATargetlessRow_When_ItNamesASection()
    {
        await Seed.PlanScopeItemAsync(company, plan, new PlanScopeRow(Section: "Navigation"), Cancellation);

        Assert.That(await Rows.SectionNamesAsync(company, plan, Cancellation), Is.EqualTo(new[] { "Navigation" }), "the empty section reloads");
    }

    [Test]
    public void Should_RefuseTwoTargets_When_TheRowNamesASectionToo()
    {
        var row = new PlanScopeRow(SuiteId: suite, CaseId: testCase, Section: "Navigation");

        var refused = Assert.ThrowsAsync<PostgresException>(() => Seed.PlanScopeItemAsync(company, plan, row, Cancellation));

        Assert.That(refused.ConstraintName, Is.EqualTo(Constraint));
    }
}
