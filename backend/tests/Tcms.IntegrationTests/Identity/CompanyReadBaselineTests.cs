using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// The <c>company:read</c> baseline: every member answers <c>company:read</c> at COMPANY scope — for every built-in
/// role that holds it, derived from the catalogue — every join path grants it, re-granting writes nothing, and a
/// member without it fails closed. Ported from <c>backend/src/test/java/com/tcms/identity/CompanyReadBaselineTest.java</c>.
/// </summary>
/// <remarks>
/// The baseline itself is the SQL function, run here exactly as provisioning and acceptance run it
/// (<see cref="Seed.CompanyReadBaselineAsync"/>); the answers come from <see cref="Tcms.Identity.IPermissionEvaluator"/>,
/// <see cref="Tcms.Identity.IAdminDirectory"/> and <see cref="Tcms.Identity.IRoleAssignmentRepository"/>, which B2
/// implements. Until then every test is red on their <see cref="NotImplementedException"/>.
/// </remarks>
[TestFixture]
public sealed class CompanyReadBaselineTests : InProcessTest
{
    private const string ReadCompany = "company:read";

    private Guid company;
    private Guid project;
    private Guid plain;

    private IdentityFlow Flow => new(App);

    private IdentityProbe Catalogue => new(Postgres.OwnerConnectionString);

    [SetUp]
    public async Task SeedAMemberWithOnlyTheBaseline()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.ProjectAsync(company, "BSL", Cancellation);
        plain = await Seed.AccountAsync($"plain-{Ids.NewId():N}@baseline.test", "P. Member", null, Cancellation);
        await Seed.MembershipAsync(company, plain, "P. Member", MembershipState.Active, Cancellation);
        await Seed.CompanyReadBaselineAsync(company, Cancellation);
    }

    [Test]
    public async Task Should_AnswerCompanyReadAtCompanyScope_When_AMemberHoldsAnyBuiltInRoleThatHoldsIt()
    {
        var holders = await Catalogue.RolesHoldingAsync(ReadCompany, Cancellation);
        var personas = await new RolePersonaSeeder(Seed, Ids).SeedAsync(company, project, holders, Cancellation);

        var companyWide = await Flow.EvaluateCompanyWideEachAsync(company, personas.Select(persona => persona.UserId), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(holders, Is.Not.Empty, "no role holds company:read at all: the catalogue read is broken, not this");
            Assert.That(
                personas.Where(persona => !companyWide[persona.UserId].Has(ReadCompany)).Select(persona => $"{persona.Role.Name} ({persona.Role.Scope})"),
                Is.Empty,
                "these roles cannot answer company:read at company scope. The repair is the Company Member baseline, not a "
                + "wider evaluator: 'held anywhere in this company' would make project:contribute on one project company-wide.");
        });
    }

    [Test]
    public async Task Should_AnswerCompanyRead_When_TheMemberHoldsNoRoleAtAll()
    {
        var companyWide = await Flow.EvaluateCompanyWideAsync(company, plain, Cancellation);

        Assert.That(companyWide.Has(ReadCompany), Is.True, "the one thing §A3 says every member holds");
    }

    [Test]
    public async Task Should_CarryNothingButCompanyRead_When_OnlyTheBaselineIsHeld()
    {
        var companyWide = await Flow.EvaluateCompanyWideAsync(company, plain, Cancellation);
        var onProject = await Flow.EvaluateAsync(company, plain, project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(companyWide.Keys, Is.EquivalentTo(new[] { ReadCompany }), "the baseline is exactly company:read");
            Assert.That(onProject.Keys, Is.EquivalentTo(new[] { ReadCompany }),
                "a member with no project grant sees nothing OF a project: membership is not project visibility (§A1)");
        });
    }

    [Test]
    public async Task Should_FailClosedUntilTheBaselineIsGranted_When_AMemberHoldsOnlyAProjectRole()
    {
        var stranger = await Seed.AccountAsync($"stranger-{Ids.NewId():N}@baseline.test", "S. Stranger", null, Cancellation);
        await Seed.MembershipAsync(company, stranger, "S. Stranger", MembershipState.Active, Cancellation);
        await Seed.ProjectGrantAsync(company, RoleIds.Member, stranger, project, Cancellation); // 034: was Viewer. A Member: no project role carries company:read now, so the grant alone must answer nothing company-wide.
        await Seed.DeleteCompanyReadBaselineAsync(company, stranger, Cancellation);

        var withoutBaseline = await Flow.EvaluateCompanyWideAsync(company, stranger, Cancellation);
        var reachWithout = await Flow.ReachOfAsync(company, stranger, Cancellation);
        await Seed.CompanyReadBaselineAsync(company, Cancellation);
        var withBaseline = await Flow.EvaluateCompanyWideAsync(company, stranger, Cancellation);
        var reachWith = await Flow.ReachOfAsync(company, stranger, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(withoutBaseline.Has(ReadCompany), Is.False,
                "a PROJECT-scope grant must not answer company:read company-wide");
            Assert.That(reachWithout.ReadsCompany, Is.False, "the admin surface asks the same question");
            Assert.That(reachWithout.VisibleProjects, Is.EqualTo(new[] { project }), "the project grant still confers project:read");
            Assert.That(withBaseline.Has(ReadCompany), Is.True, "after the top-up");
            Assert.That(reachWith.ReadsCompany, Is.True, "after the top-up");
        });
    }

    [Test]
    public async Task Should_WriteNothing_When_TheBaselineIsGrantedAgain()
    {
        var first = await Seed.CompanyReadBaselineAsync(company, Cancellation);
        var second = await Seed.CompanyReadBaselineAsync(company, Cancellation);
        var grants = await Flow.RoleAssignmentsOfAsync(company, plain, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Zero, "everyone already has it");
            Assert.That(second, Is.Zero);
            Assert.That(grants.Count(grant => grant.RoleId == RoleIds.CompanyMember), Is.EqualTo(1),
                "two baseline rows would be two grants; the partial unique index makes that impossible");
        });
    }

    [Test]
    public async Task Should_NotGrantIt_When_TheMembershipIsRemoved()
    {
        var leaver = await Seed.AccountAsync($"leaver-{Ids.NewId():N}@baseline.test", "L. Leaver", null, Cancellation);
        await Seed.MembershipAsync(company, leaver, "L. Leaver", MembershipState.Active, Cancellation);
        await Seed.MembershipStateAsync(company, leaver, MembershipState.Removed, Cancellation);

        await Seed.CompanyReadBaselineAsync(company, Cancellation);
        var grants = await Flow.RoleAssignmentsOfAsync(company, leaver, Cancellation);

        Assert.That(grants.Count(grant => grant.RoleId == RoleIds.CompanyMember), Is.Zero,
            "a grant handed back to someone offboarded is a row an administrator must know to delete, again");
    }
}
