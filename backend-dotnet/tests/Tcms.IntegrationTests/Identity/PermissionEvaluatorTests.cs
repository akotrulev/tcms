using Tcms.Identity;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// The permission evaluator: the union of the SYSTEM, COMPANY and PROJECT terms, the gates that zero it, the OWN
/// qualifier, inheritance and its override, and the scope's memo — with personas 3 (an ACTIVE member holding no grant)
/// and 4 (Company Admin in Acme, Test Engineer in Globex) of the isolation suite. Ported from
/// <c>backend/src/test/java/com/tcms/identity/PermissionEvaluatorTest.java</c>.
/// </summary>
/// <remarks>
/// <para>The fixture is hostile on purpose: every company's project has the same key, so no test passes by having
/// read the convenient row. It is seeded once per fixture under fresh ids; the two tests that delete a grant seed their
/// own Test Lead, so no test changes a row another reads.</para>
/// <para>The Java memoized per transaction; the .NET evaluator memoizes per DI scope, so "one transaction" reads "one
/// scope" (<see cref="IdentityFlow"/>). A null project id is <see cref="Guid.Empty"/> here.</para>
/// <para>Drives <see cref="IPermissionEvaluator"/> and <see cref="PermissionSet"/>, which B2 implements; until then
/// every test is red on their <see cref="NotImplementedException"/>.</para>
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class PermissionEvaluatorTests : DotnetOnlyTest
{
    private Guid acme;
    private Guid globex;
    private Guid zenith;
    private Guid acmeProject;
    private Guid acmeSecondProject;
    private Guid globexProject;
    private Guid zenithProject;
    private Guid lead;
    private Guid memberNoGrant;
    private Guid crossCompany;
    private Guid instanceOperator;
    private Guid teamEngineer;
    private Guid invitedOnly;
    private Guid deactivatedOperator;
    private Guid zenithLead;
    private Guid dualGrant;
    private Guid inheritor;
    private Guid qualifiedInheritor;
    private RoleQualifierOverride? qualifiers;

    private IdentityFlow Flow => new(App);

    private RoleQualifierOverride Qualifiers => qualifiers ?? throw new InvalidOperationException("SeedThePersonas has not run.");

    [OneTimeSetUp]
    public async Task SeedThePersonas()
    {
        qualifiers = new RoleQualifierOverride(Postgres.OwnerConnectionString);
        acme = await Seed.CompanyAsync(Cancellation);
        globex = await Seed.CompanyAsync(Cancellation);
        zenith = await Seed.SuspendedCompanyAsync(Cancellation);
        acmeProject = await Seed.ProjectAsync(acme, "OLB", Cancellation);
        acmeSecondProject = await Seed.ProjectAsync(acme, "OLB2", Cancellation);
        globexProject = await Seed.ProjectAsync(globex, "OLB", Cancellation);
        zenithProject = await Seed.ProjectAsync(zenith, "OLB", Cancellation);

        lead = await Seed.LabelledAccountAsync("lead", Cancellation);
        memberNoGrant = await Seed.LabelledAccountAsync("nogrant", Cancellation);
        crossCompany = await Seed.LabelledAccountAsync("cross", Cancellation);
        instanceOperator = await Seed.LabelledAccountAsync("operator", Cancellation);
        teamEngineer = await Seed.LabelledAccountAsync("team", Cancellation);
        invitedOnly = await Seed.LabelledAccountAsync("invited", Cancellation);
        zenithLead = await Seed.LabelledAccountAsync("zenith", Cancellation);
        dualGrant = await Seed.LabelledAccountAsync("dual", Cancellation);
        inheritor = await Seed.LabelledAccountAsync("inheritor", Cancellation);
        qualifiedInheritor = await Seed.LabelledAccountAsync("qualified", Cancellation);
        deactivatedOperator = await Seed.LabelledAccountAsync("gone", Cancellation);
        await Seed.DeactivateAsync(deactivatedOperator, Cancellation);
        await Seed.InstanceAdminAsync(instanceOperator, Cancellation);
        await Seed.InstanceAdminAsync(deactivatedOperator, Cancellation);

        await Seed.MembershipAsync(acme, lead, "Lead", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, memberNoGrant, "No Grant", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, crossCompany, "Cross", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, teamEngineer, "Team Engineer", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, invitedOnly, "Invitee", MembershipState.Invited, Cancellation);
        await Seed.MembershipAsync(acme, deactivatedOperator, "Former Operator", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, dualGrant, "Dual Grant", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, inheritor, "Inheritor", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, qualifiedInheritor, "Qualified Inheritor", MembershipState.Active, Cancellation);
        var qaTeam = await Seed.TeamAsync(acme, "QA", Cancellation);
        await Seed.TeamMemberAsync(acme, qaTeam, teamEngineer, Cancellation);

        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, lead, acmeProject, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, invitedOnly, acmeProject, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, deactivatedOperator, acmeProject, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, crossCompany, Cancellation);
        await Seed.TeamProjectGrantAsync(acme, RoleIds.TestEngineer, qaTeam, acmeProject, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, dualGrant, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, dualGrant, acmeProject, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.TestLead, inheritor, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Viewer, inheritor, acmeProject, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.TestEngineer, qualifiedInheritor, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, qualifiedInheritor, acmeProject, Cancellation);

        await Seed.MembershipAsync(globex, crossCompany, "Cross (Vendor)", MembershipState.Active, Cancellation);
        await Seed.ProjectGrantAsync(globex, RoleIds.TestEngineer, crossCompany, globexProject, Cancellation);

        await Seed.MembershipAsync(zenith, zenithLead, "Zenith Lead", MembershipState.Active, Cancellation);
        await Seed.ProjectGrantAsync(zenith, RoleIds.TestLead, zenithLead, zenithProject, Cancellation);
    }

    [TearDown]
    public async Task RestoreTheCatalogue()
    {
        await Qualifiers.RestoreAsync(Cancellation);
    }

    [Test]
    public async Task Should_ResolveToNothing_When_AMemberWithNoGrantAsksAboutAProjectInTheirOwnCompany()
    {
        var permissions = await Flow.EvaluateAsync(acme, memberNoGrant, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(permissions.IsEmpty, Is.True, "company membership conveys authentication and ZERO project visibility");
            Assert.That(permissions.Has("case:read"), Is.False);
            Assert.That(permissions.Has("project:read"), Is.False);
        });
    }

    [Test]
    public async Task Should_HoldNothingCompanyWide_When_AMemberHasNoGrant()
    {
        var permissions = await Flow.EvaluateCompanyWideAsync(acme, memberNoGrant, Cancellation);

        Assert.That(permissions.IsEmpty, Is.True);
    }

    [Test]
    public async Task Should_YieldPermissions_When_AGrantHolderAsksAboutTheSameProject()
    {
        var permissions = await Flow.EvaluateAsync(acme, lead, acmeProject, Cancellation);

        Assert.That(permissions.Has("case:read"), Is.True, "the fixture is real: 'sees nothing' is not an empty project");
    }

    [Test]
    public async Task Should_HoldCompanyAdminCapability_When_TheCrossCompanyUserIsInAcme()
    {
        var companyWide = await Flow.EvaluateCompanyWideAsync(acme, crossCompany, Cancellation);
        var onProject = await Flow.EvaluateAsync(acme, crossCompany, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(companyWide.HasAll("company:settings", "company:members", "project:create"), Is.True);
            Assert.That(onProject.HasAll("suite:delete", "run:close", "case:approve"), Is.True,
                "COMPANY scope covers every project, present and future, with no project grant");
        });
    }

    [Test]
    public async Task Should_HoldOnlyTestEngineerCapability_When_TheCrossCompanyUserIsInGlobex()
    {
        var globexSet = await Flow.EvaluateAsync(globex, crossCompany, globexProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(globexSet.HasAll("case:create", "case:edit", "run:execute"), Is.True);
            Assert.That(globexSet.Has("company:settings"), Is.False, "Company Admin in Acme confers nothing in Globex");
            Assert.That(globexSet.Has("project:create"), Is.False);
            Assert.That(globexSet.Has("case:approve"), Is.False);
            Assert.That(globexSet.Has("project:members"), Is.False, "Lead-and-up: a contributor must not have it");
            Assert.That(globexSet.Has("project:settings"), Is.False);
        });
    }

    [Test]
    public async Task Should_NotAccumulate_When_EvaluationSwitchesCompaniesBackAndForth()
    {
        var acmeFirst = await Flow.EvaluateCompanyWideAsync(acme, crossCompany, Cancellation);
        var globexBetween = await Flow.EvaluateAsync(globex, crossCompany, globexProject, Cancellation);
        var acmeAgain = await Flow.EvaluateCompanyWideAsync(acme, crossCompany, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(acmeFirst.Has("company:settings"), Is.True, "Acme");
            Assert.That(globexBetween.Has("company:settings"), Is.False, "then Globex");
            Assert.That(acmeAgain.Has("company:settings"), Is.True, "then Acme again");
        });
    }

    [Test]
    public async Task Should_ResolveToNothing_When_TheProjectBelongsToAnotherCompany()
    {
        var foreign = await Flow.EvaluateAsync(acme, crossCompany, globexProject, Cancellation);
        var own = await Flow.EvaluateAsync(acme, crossCompany, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(foreign.IsEmpty, Is.True,
                "a COMPANY grant carries no project id: a foreign project must not pick up this company's grants");
            Assert.That(own.HasAll("case:create", "case:approve"), Is.True, "the boundary working, not a powerless user");
        });
    }

    [Test]
    public async Task Should_ResolveToNothing_When_TheProjectDoesNotExist()
    {
        var permissions = await Flow.EvaluateAsync(acme, crossCompany, Ids.NewId(), Cancellation);

        Assert.That(permissions.IsEmpty, Is.True, "unreachable and non-existent are indistinguishable (§6t)");
    }

    [Test]
    public async Task Should_ConveyNothing_When_TheMembershipIsOnlyInvited()
    {
        var permissions = await Flow.EvaluateAsync(acme, invitedOnly, acmeProject, Cancellation);

        Assert.That(permissions.IsEmpty, Is.True, "the Test Lead grant exists and is deliberately ignored");
    }

    [Test]
    public async Task Should_HoldNothingAnywhere_When_TheAccountIsDeactivated()
    {
        var onProject = await Flow.EvaluateAsync(acme, deactivatedOperator, acmeProject, Cancellation);
        var companyWide = await Flow.EvaluateCompanyWideAsync(acme, deactivatedOperator, Cancellation);
        var instanceWide = await Flow.EvaluateInstanceWideAsync(deactivatedOperator, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(onProject.IsEmpty, Is.True, "on the project");
            Assert.That(companyWide.IsEmpty, Is.True, "company-wide");
            Assert.That(instanceWide.IsEmpty, Is.True, "a deactivated operator loses Instance Admin too, or it is no off switch");
        });
    }

    [Test]
    public async Task Should_ZeroItsMembers_When_TheCompanyIsSuspended()
    {
        var permissions = await Flow.EvaluateAsync(zenith, zenithLead, zenithProject, Cancellation);

        Assert.That(permissions.IsEmpty, Is.True, "the status column enforces nothing on its own; this code does");
    }

    [Test]
    public async Task Should_StillReachASuspendedCompany_When_TheCallerIsAnInstanceAdmin()
    {
        var permissions = await Flow.EvaluateAsync(zenith, instanceOperator, zenithProject, Cancellation);

        Assert.That(permissions.CoversEverything, Is.True, "suspend-never-delete needs SYSTEM to survive suspension");
    }

    [Test]
    public async Task Should_HoldEverything_When_AnInstanceAdminIsAMemberOfNoCompany()
    {
        var member = await Flow.IsActiveMemberAsync(acme, instanceOperator, Cancellation);
        var permissions = await Flow.EvaluateAsync(acme, instanceOperator, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(member, Is.False, "fixture precondition: the operator is deliberately not a member");
            Assert.That(permissions.CoversEverything, Is.True,
                "an operator provisions a company before any membership exists");
        });
    }

    [Test]
    public async Task Should_DeriveFullCoverageFromTheCatalogue_When_AnInstanceAdminIsEvaluated()
    {
        var permissions = await Flow.EvaluateAsync(acme, instanceOperator, acmeProject, Cancellation);
        var catalogue = await Flow.CatalogueKeysAsync();

        Assert.Multiple(() =>
        {
            Assert.That(permissions.Keys, Has.Count.EqualTo(catalogue.Count), "every catalogued permission, counted");
            Assert.That(permissions.Keys, Is.EquivalentTo(catalogue));
            Assert.That(permissions.Keys, Does.Not.Contain("*"), "never a stored wildcard");
        });
    }

    [Test]
    public async Task Should_ResolveSystemGrants_When_NoCompanyIsOpen()
    {
        var permissions = await Flow.EvaluateInstanceWideAsync(instanceOperator, Cancellation);

        Assert.That(permissions.CoversEverything, Is.True, "the sign-in path asks before any company is chosen");
    }

    [Test]
    public async Task Should_HoldNothingInstanceWide_When_TheUserIsACompanyAdmin()
    {
        var instanceWide = await Flow.EvaluateInstanceWideAsync(crossCompany, Cancellation);
        var companyWide = await Flow.EvaluateCompanyWideAsync(acme, crossCompany, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(instanceWide.IsEmpty, Is.True, "company grants live in another table than SYSTEM grants");
            Assert.That(companyWide.Has("company:delete"), Is.False, "company:delete is SYSTEM scope");
        });
    }

    [Test]
    public async Task Should_ConferTheTeamsRole_When_TheRoleIsGrantedToTheTeam()
    {
        var permissions = await Flow.EvaluateAsync(acme, teamEngineer, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(permissions.HasAll("case:create", "case:edit", "run:execute"), Is.True);
            Assert.That(permissions.Has("case:approve"), Is.False, "Test Engineer, not Test Lead: the team must not widen the role");
        });
    }

    [Test]
    public async Task Should_ConferNothingInAnotherCompany_When_TheGrantIsATeams()
    {
        var permissions = await Flow.EvaluateAsync(globex, teamEngineer, globexProject, Cancellation);

        Assert.That(permissions.IsEmpty, Is.True);
    }

    [Test]
    public async Task Should_HoldTheTwoLinesBetweenTestEngineerAndTestLead_When_AskedThroughTheEvaluator()
    {
        var engineer = await Flow.EvaluateAsync(acme, teamEngineer, acmeProject, Cancellation);
        var leadSet = await Flow.EvaluateAsync(acme, lead, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(engineer.HasAll("case:create", "case:edit", "plan:create", "run:create"), Is.True);
            Assert.That(engineer.HasAll("case:delete", "evidence:delete", "plan:delete"), Is.True);
            Assert.That(engineer.HasAll("suite:delete", "artifact:delete", "run:close", "result:amend", "doc:publish"), Is.True,
                "the five V52 moved down");
            Assert.That(leadSet.HasAll("suite:delete", "plan:delete", "run:close", "result:amend"), Is.True);
            Assert.That(engineer.HasAll("case:review", "suite:review", "plan:review"), Is.True, "contributors review");
            Assert.That(engineer.HasAny("case:approve", "suite:approve", "plan:approve"), Is.False, "only Lead+ signs off");
            Assert.That(leadSet.HasAll("case:approve", "suite:approve", "plan:approve"), Is.True);
            Assert.That(engineer.HasAny("project:settings", "project:members", "project:audit", "integration:manage"), Is.False,
                "content, not configuration");
            Assert.That(leadSet.HasAll("project:settings", "project:members", "project:audit", "integration:manage"), Is.True);
        });
    }

    [Test]
    public void Should_Throw_When_EvaluatingWithNoCompanyContext()
    {
        Assert.ThrowsAsync<CompanyContextMissingException>(
            () => Flow.EvaluateWithNoCompanyAsync(lead, acmeProject, Cancellation),
            "an empty answer would be indistinguishable from a denial and hide a missing company forever");
    }

    [Test]
    public void Should_RefuseAnEmptyProjectId_When_EvaluatingAProject()
    {
        var refused = Assert.ThrowsAsync<ArgumentException>(() => Flow.EvaluateAsync(acme, lead, Guid.Empty, Cancellation));

        Assert.That(refused?.Message, Does.Contain("EvaluateCompanyWide"), "it would silently answer a company-wide question");
    }

    [Test]
    public async Task Should_Throw_When_ThePermissionKeyIsUnknown()
    {
        var permissions = await Flow.EvaluateAsync(acme, lead, acmeProject, Cancellation);

        var refused = Assert.Throws<ArgumentException>(() => permissions.Has("case:edt"));

        Assert.That(refused?.Message, Does.Contain("Unknown permission key"), "a typo is never a denial");
    }

    [Test]
    public async Task Should_ValidateEveryArgument_When_HasAnyMeetsAMatchFirst()
    {
        var permissions = await Flow.EvaluateAsync(acme, lead, acmeProject, Cancellation);

        Assert.Throws<ArgumentException>(() => permissions.HasAny("case:read", "case:edt"),
            "short-circuiting on the first match would let the typo through");
    }

    [Test]
    public async Task Should_NotFoldInAProjectsGrants_When_EvaluatingCompanyWide()
    {
        var companyWide = await Flow.EvaluateCompanyWideAsync(acme, lead, Cancellation);
        var onProject = await Flow.EvaluateAsync(acme, lead, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(companyWide.Has("project:settings"), Is.False, "authority over one project is not over the company");
            Assert.That(onProject.Has("project:settings"), Is.True);
        });
    }

    [Test]
    public async Task Should_QualifyAll_When_ATestLeadDeletesCases()
    {
        var qualifier = await Flow.QualifierOfAsync(acme, lead, acmeProject, "case:delete", Cancellation);

        Assert.That(qualifier, Is.EqualTo(PermissionQualifier.All), "a Test Lead deletes anything");
    }

    [Test]
    public async Task Should_QualifyAll_When_ATeamGrantedTestEngineerDeletesCases()
    {
        var qualifier = await Flow.QualifierOfAsync(acme, teamEngineer, acmeProject, "case:delete", Cancellation);

        Assert.That(qualifier, Is.EqualTo(PermissionQualifier.All), "V51 reversed V12's OWN; through a team grant, so the value survives the hop");
    }

    [Test]
    public async Task Should_QualifyAll_When_ATeamGrantedTestEngineerDeletesEvidence()
    {
        var qualifier = await Flow.QualifierOfAsync(acme, teamEngineer, acmeProject, "evidence:delete", Cancellation);

        Assert.That(qualifier, Is.EqualTo(PermissionQualifier.All), "the other half of V51");
    }

    [Test]
    public async Task Should_QualifyAll_When_ATeamGrantedTestEngineerEditsCases()
    {
        var qualifier = await Flow.QualifierOfAsync(acme, teamEngineer, acmeProject, "case:edit", Cancellation);

        Assert.That(qualifier, Is.EqualTo(PermissionQualifier.All), "editing is producing, and stays unqualified");
    }

    [Test]
    public async Task Should_KeepAll_When_ACompanyAdminIsAlsoTheProjectsTestEngineer()
    {
        var qualifier = await Flow.QualifierOfAsync(acme, dualGrant, acmeProject, "case:delete", Cancellation);

        Assert.That(qualifier, Is.EqualTo(PermissionQualifier.All), "strongest wins: an added role never subtracts");
    }

    [Test]
    public async Task Should_QualifyNone_When_ThePermissionIsNotHeld()
    {
        var qualifier = await Flow.QualifierOfAsync(acme, memberNoGrant, acmeProject, "case:delete", Cancellation);

        Assert.That(qualifier, Is.EqualTo(PermissionQualifier.None), "NONE is not OWN: nothing held, no rows covered");
    }

    [Test]
    public async Task Should_QualifyNone_When_AnyGateZeroesTheUnion()
    {
        var deactivated = await Flow.QualifierOfAsync(acme, deactivatedOperator, acmeProject, "case:delete", Cancellation);
        var suspended = await Flow.QualifierOfAsync(zenith, zenithLead, zenithProject, "case:delete", Cancellation);
        var invited = await Flow.QualifierOfAsync(acme, invitedOnly, acmeProject, "case:delete", Cancellation);
        var foreign = await Flow.QualifierOfAsync(acme, crossCompany, globexProject, "case:delete", Cancellation);
        var absent = await Flow.QualifierOfAsync(acme, lead, Ids.NewId(), "case:delete", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(deactivated, Is.EqualTo(PermissionQualifier.None), "a deactivated account");
            Assert.That(suspended, Is.EqualTo(PermissionQualifier.None), "a suspended company");
            Assert.That(invited, Is.EqualTo(PermissionQualifier.None), "an unaccepted invitation");
            Assert.That(foreign, Is.EqualTo(PermissionQualifier.None), "a project outside the active company");
            Assert.That(absent, Is.EqualTo(PermissionQualifier.None), "a project that does not exist");
        });
    }

    [Test]
    public void Should_Throw_When_TheQualifiersKeyIsATypo()
    {
        var refused = Assert.ThrowsAsync<ArgumentException>(
            () => Flow.QualifierOfAsync(acme, lead, acmeProject, "case:delet", Cancellation));

        Assert.That(refused?.Message, Does.Contain("case:delet"), "NONE from a typo would read as a denial");
    }

    [Test]
    public void Should_RefuseAnEmptyProjectId_When_AskingForAQualifier()
    {
        Assert.ThrowsAsync<ArgumentException>(() => Flow.QualifierOfAsync(acme, lead, Guid.Empty, "case:delete", Cancellation));
    }

    [Test]
    public async Task Should_AgreeOnEveryKeyInTheCatalogue_When_TheSetAndTheQualifierAreAsked()
    {
        var disagreements = await Flow.QualifierDisagreementsAsync(
            acme, [lead, teamEngineer, dualGrant, inheritor, memberNoGrant], acmeProject, Cancellation);

        Assert.That(disagreements, Is.Empty,
            "a held key names the rows it covers, and a key not held reports NONE: the two questions are one traversal");
    }

    [Test]
    public void Should_RefuseToBuildAHeldPermissionCoveringNoRows_When_ASetIsMade()
    {
        var refused = Assert.ThrowsAsync<ArgumentException>(
            () => Flow.PermissionSetOfAsync(new Dictionary<string, PermissionQualifier> { ["case:delete"] = PermissionQualifier.None }));

        Assert.That(refused?.Message, Does.Contain("ABSENT"), "'held, covering nothing' is unrepresentable");
    }

    [Test]
    public async Task Should_InheritTheCompanyWideRole_When_TheProjectHasNoGrantOfItsOwn()
    {
        var permissions = await Flow.EvaluateAsync(acme, inheritor, acmeSecondProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(permissions.Has("plan:create"), Is.True);
            Assert.That(permissions.Has("project:read"), Is.True);
        });
    }

    [Test]
    public async Task Should_ReplaceTheInheritedRole_When_TheProjectGrantConfersLess()
    {
        var permissions = await Flow.EvaluateAsync(acme, inheritor, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(permissions.Has("plan:create"), Is.False,
                "a company-wide Test Lead who is the project's Viewer: a union here is the bug");
            Assert.That(permissions.Has("project:read"), Is.True, "the override replaces, it does not revoke");
        });
    }

    [Test]
    public async Task Should_OverrideOnlyThatProject_When_AProjectGrantReplacesTheInheritedRole()
    {
        var elsewhere = await Flow.EvaluateAsync(acme, inheritor, acmeSecondProject, Cancellation);
        var overridden = await Flow.EvaluateAsync(acme, inheritor, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(elsewhere.Has("plan:create"), Is.True, "the inherited role still applies elsewhere");
            Assert.That(overridden.Has("plan:create"), Is.False, "and is replaced where the project spoke");
        });
    }

    [Test]
    public async Task Should_NeverOverrideACompanyScopeRole_When_AProjectGrantsLess()
    {
        var permissions = await Flow.EvaluateAsync(acme, dualGrant, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(permissions.Has("company:members"), Is.True,
                "otherwise anyone holding project:members could neutralise the company's administrator on a project");
            Assert.That(permissions.Has("case:create"), Is.True, "COMPANY-scope keys are unioned, not replaced");
        });
    }

    [Test]
    public async Task Should_ConferNoCompanyAuthority_When_ARoleIsInheritedByEveryProject()
    {
        var companyWide = await Flow.EvaluateCompanyWideAsync(acme, inheritor, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(companyWide.Has("project:create"), Is.False, "leading every project is not administering the company");
            Assert.That(companyWide.Has("company:settings"), Is.False);
        });
    }

    [Test]
    [NonParallelizable]
    public async Task Should_OverrideTheQualifierToo_When_AProjectGrantReplacesTheInheritedRole()
    {
        await Qualifiers.SetAsync(RoleIds.TestEngineer, "artifact:edit", "PLAN_SCOPE", Cancellation);

        var onTheProject = await Flow.QualifierOfAsync(acme, qualifiedInheritor, acmeProject, "artifact:edit", Cancellation);
        var elsewhere = await Flow.QualifierOfAsync(acme, qualifiedInheritor, acmeSecondProject, "artifact:edit", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(onTheProject, Is.EqualTo(PermissionQualifier.All), "the project's Test Lead grant replaces the inherited one");
            Assert.That(elsewhere, Is.EqualTo(PermissionQualifier.PlanScope), "the inherited Test Engineer applies where the project said nothing");
        });
    }

    [Test]
    public async Task Should_AnswerWithTheSameInstance_When_TheQuestionRepeatsInOneScope()
    {
        var (first, second) = await Flow.EvaluateTwiceAsync(acme, lead, acmeProject, Cancellation);

        Assert.That(second, Is.SameAs(first), "one scope, one resolution");
    }

    [Test]
    public async Task Should_KeepProjectAndCompanyAnswersApart_When_BothAreAskedInOneScope()
    {
        var (onProject, companyWide) = await Flow.EvaluateBothScopesAsync(acme, lead, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(onProject.Has("project:settings"), Is.True, "on the project");
            Assert.That(companyWide.Has("project:settings"), Is.False, "the memo key keeps the company answer its own");
        });
    }

    [Test]
    public async Task Should_SeeARevokeOnTheNextScope_When_TheMemoDiesWithItsScope()
    {
        var revocable = await Seed.LabelledAccountAsync("revocable", Cancellation);
        await Seed.MembershipAsync(acme, revocable, "Revocable Lead", MembershipState.Active, Cancellation);
        var grant = await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, revocable, acmeProject, Cancellation);
        var before = await Flow.EvaluateAsync(acme, revocable, acmeProject, Cancellation);

        await Flow.RevokeAsync(acme, grant, Cancellation);
        var after = await Flow.EvaluateAsync(acme, revocable, acmeProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.Has("case:edit"), Is.True, "before");
            Assert.That(after.IsEmpty, Is.True, "a revoke is effective on the very next scope");
        });
    }

    [Test]
    public async Task Should_NeedTheForgetSeam_When_AGrantIsDeletedInsideTheScope()
    {
        var revocable = await Seed.LabelledAccountAsync("revocable-inside", Cancellation);
        await Seed.MembershipAsync(acme, revocable, "Revocable Lead", MembershipState.Active, Cancellation);
        var grant = await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, revocable, acmeProject, Cancellation);

        var (before, afterDelete, afterForget) = await Flow.RevokeInsideOneScopeAsync(acme, revocable, acmeProject, grant, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.Has("case:edit"), Is.True, "before");
            Assert.That(afterDelete, Is.SameAs(before), "the scope reads its pre-write answer until the seam is called");
            Assert.That(afterForget.IsEmpty, Is.True, "after the seam, the scope sees its own write");
        });
    }
}
