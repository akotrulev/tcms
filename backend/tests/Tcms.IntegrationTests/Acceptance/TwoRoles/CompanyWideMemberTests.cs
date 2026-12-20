using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>
/// AC8, AC9, AC10, AC15 and AC16 of <c>docs/specs/2026-12-12-two-project-roles-design.md</c>: Member on every project, the
/// first Manager, who may be Manager, the role names served and self-approval (TP-011, TP-018, TP-026, TP-027, TP-031,
/// TP-036, TP-056).
/// </summary>
[TestFixture]
public sealed class CompanyWideMemberTests : TwoRolesTest
{
    private static readonly TestCaseData[] RefusedManagerGrants =
    [
        new TestCaseData((Func<Guid, Guid, Guid, RoleAssignmentInput>)((_, person, _) =>
            new RoleAssignmentInput(projectId: null, roleId: RoleIds.Manager, teamId: null, userId: person)))
            .SetArgDisplayNames("a person on every project"),
        new TestCaseData((Func<Guid, Guid, Guid, RoleAssignmentInput>)((project, _, team) =>
            new RoleAssignmentInput(projectId: project, roleId: RoleIds.Manager, teamId: team, userId: null)))
            .SetArgDisplayNames("a team on one project"),
        new TestCaseData((Func<Guid, Guid, Guid, RoleAssignmentInput>)((_, _, team) =>
            new RoleAssignmentInput(projectId: null, roleId: RoleIds.Manager, teamId: team, userId: null)))
            .SetArgDisplayNames("a team on every project"),
    ];

    private static readonly TestCaseData[] AcceptedGrants =
    [
        new TestCaseData((Func<Guid, Guid, Guid, RoleAssignmentInput>)((project, person, _) =>
            new RoleAssignmentInput(projectId: project, roleId: RoleIds.Manager, teamId: null, userId: person)))
            .SetArgDisplayNames("Manager to a person on one project"),
        new TestCaseData((Func<Guid, Guid, Guid, RoleAssignmentInput>)((project, person, _) =>
            new RoleAssignmentInput(projectId: project, roleId: RoleIds.Member, teamId: null, userId: person)))
            .SetArgDisplayNames("Member to a person on one project"),
        new TestCaseData((Func<Guid, Guid, Guid, RoleAssignmentInput>)((_, person, _) =>
            new RoleAssignmentInput(projectId: null, roleId: RoleIds.Member, teamId: null, userId: person)))
            .SetArgDisplayNames("Member to a person on every project"),
        new TestCaseData((Func<Guid, Guid, Guid, RoleAssignmentInput>)((project, _, team) =>
            new RoleAssignmentInput(projectId: project, roleId: RoleIds.Member, teamId: team, userId: null)))
            .SetArgDisplayNames("Member to a team on one project"),
        new TestCaseData((Func<Guid, Guid, Guid, RoleAssignmentInput>)((_, _, team) =>
            new RoleAssignmentInput(projectId: null, roleId: RoleIds.Member, teamId: team, userId: null)))
            .SetArgDisplayNames("Member to a team on every project"),
    ];

    private static readonly TestCaseData[] UnchangeableGrants =
    [
        new TestCaseData((Func<Seed, TwoRolesWorld, Guid, CancellationToken, Task<Guid>>)((seed, world, team, cancellationToken) =>
            seed.TeamProjectGrantAsync(world.Company, RoleIds.Member, team, world.Alpha, cancellationToken)), RoleIds.Manager)
            .SetArgDisplayNames("a team to Manager"),
        new TestCaseData((Func<Seed, TwoRolesWorld, Guid, CancellationToken, Task<Guid>>)((seed, world, _, cancellationToken) =>
            seed.CompanyGrantAsync(world.Company, RoleIds.Member, world.Nina.Id, cancellationToken)), RoleIds.Manager)
            .SetArgDisplayNames("a company-wide grant to Manager"),
        new TestCaseData((Func<Seed, TwoRolesWorld, Guid, CancellationToken, Task<Guid>>)((_, world, _, _) =>
            Task.FromResult(world.MiloGrant)), RoleIds.CompanyAdmin)
            .SetArgDisplayNames("a project grant to Company Admin"),
    ];

    private static readonly TestCaseData[] FirstManagers =
    [
        new TestCaseData((Func<Seed, TwoRolesWorld, CancellationToken, Task<(Guid? Asked, Guid Expected)>>)((_, world, _) =>
            Task.FromResult<(Guid?, Guid)>((null, world.Ada.Id))))
            .SetArgDisplayNames("nobody named: the creator"),
        new TestCaseData((Func<Seed, TwoRolesWorld, CancellationToken, Task<(Guid? Asked, Guid Expected)>>)((_, world, _) =>
            Task.FromResult<(Guid?, Guid)>((world.Nina.Id, world.Nina.Id))))
            .SetArgDisplayNames("an active member"),
        new TestCaseData((Func<Seed, TwoRolesWorld, CancellationToken, Task<(Guid? Asked, Guid Expected)>>)(async (seed, world, cancellationToken) =>
        {
            var ivy = await seed.InvitedAccountAsync($"ivy-{seed.NewId():N}@acme.test", "Ivy", cancellationToken);
            await seed.MembershipAsync(world.Company, ivy, "Ivy", MembershipState.Invited, cancellationToken);
            return (ivy, ivy);
        })).SetArgDisplayNames("an invited member"),
    ];

    private static readonly TestCaseData[] NotMembers =
    [
        new TestCaseData((Func<Seed, TwoRolesSeeder, TwoRolesWorld, CancellationToken, Task<Guid>>)((_, _, _, _) =>
            Task.FromResult(new Guid("00000000-0000-7000-8000-000000000001"))))
            .SetArgDisplayNames("an unknown id"),
        new TestCaseData((Func<Seed, TwoRolesSeeder, TwoRolesWorld, CancellationToken, Task<Guid>>)(async (_, people, _, _) =>
            (await people.PersonAsync(await people.CompanyAsync("Vertex"), "Vic")).Id))
            .SetArgDisplayNames("a member of another company"),
        new TestCaseData((Func<Seed, TwoRolesSeeder, TwoRolesWorld, CancellationToken, Task<Guid>>)(async (seed, _, world, cancellationToken) =>
        {
            await seed.ForceMembershipStateAsync(world.Company, world.Nina.Id, MembershipState.Removed, cancellationToken);
            return world.Nina.Id;
        })).SetArgDisplayNames("a removed member"),
    ];

    [Test, Category("AC9"), Category("TP-011"), Category("TC-ROLE-011")]
    public async Task Should_WorkOnOldAndNewProjects_When_APersonAndATeamAreMemberOnEveryProject()
    {
        var noor = await People.PersonAsync(World.Company, "Noor");
        var floaters = await Seed.TeamAsync(World.Company, "Floaters", Cancellation);
        await Seed.TeamMemberAsync(World.Company, floaters, noor.Id, Cancellation);
        var ada = Api.RoleAssignments(World.Ada.Session);
        var ninas = await ada.GrantAsync(
            new RoleAssignmentInput(projectId: null, roleId: RoleIds.Member, teamId: null, userId: World.Nina.Id),
            HttpStatusCode.Created, Cancellation);
        await ada.GrantAsync(
            new RoleAssignmentInput(projectId: null, roleId: RoleIds.Member, teamId: floaters, userId: null),
            HttpStatusCode.Created, Cancellation);
        var eta = await Api.Projects(World.Ada.Session).CreateAsync(
            new ProjectInput(clientId: null, color: null, description: null, firstManagerId: null, key: "ETA", name: "Eta"),
            HttpStatusCode.Created, Cancellation);
        var alphaCase = await Content.CaseAsync(await Content.SuiteAsync());
        var etaCase = await Api.Cases(World.Nina.Session).CreateJsonAsync(
            eta.Id, CaseBody.Delta("Written by Nina"), null, HttpStatusCode.Created, Cancellation);

        var ninaOnAlpha = await Api.Cases(World.Nina.Session).UpdateJsonRawAsync(
            World.Alpha, alphaCase.Id, CaseBody.Delta("Edited by Nina"), null, Cancellation);
        var noorOnEta = await Api.Cases(noor.Session).UpdateJsonRawAsync(
            eta.Id, etaCase.Id, CaseBody.Delta("Edited by Noor"), null, Cancellation);
        var promoted = await Api.RoleAssignments(World.Mara.Session).GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Manager, teamId: null, userId: World.Nina.Id), Cancellation);
        var run = await Api.Projects(World.Nina.Session).SaveSettingsRawAsync(
            World.Alpha, SettingsBodies.OnePeerReview(), Cancellation);
        var revoked = await Api.RoleAssignments(World.Mara.Session).RevokeRawAsync(ninas.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ninaOnAlpha.StatusCode, Is.EqualTo(HttpStatusCode.OK), ninaOnAlpha.Content);
            Assert.That(noorOnEta.StatusCode, Is.EqualTo(HttpStatusCode.OK), noorOnEta.Content);
            Assert.That(promoted.StatusCode, Is.EqualTo(HttpStatusCode.Created), promoted.Content);
            Assert.That(run.StatusCode, Is.EqualTo(HttpStatusCode.OK), run.Content);
            Assert.That(revoked.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), revoked.Content);
        });
    }

    [Test, Category("AC9"), Category("AC2"), Category("TP-027"), Category("TC-ROLE-031")]
    public async Task Should_HoldTheWiderOfTheCompanyAndProjectGrants_When_TheProjectGrantComesAndGoes()
    {
        await Seed.CompanyGrantAsync(World.Company, RoleIds.Member, World.Nina.Id, Cancellation);
        var testCase = await Content.CaseAsync(await Content.SuiteAsync());
        var grants = Api.RoleAssignments(World.Mara.Session);
        var nina = World.Nina.Session;
        var change = SettingsBodies.OnePeerReview();

        var withNone = await Api.Projects(nina).SaveSettingsRawAsync(World.Alpha, change, Cancellation);
        var added = await grants.GrantAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina.Id),
            HttpStatusCode.Created, Cancellation);
        var asMember = await Api.Projects(nina).SaveSettingsRawAsync(World.Alpha, change, Cancellation);
        await grants.ChangeAsync(added.Id, new RoleAssignmentChange(RoleIds.Manager), HttpStatusCode.OK, Cancellation);
        var asManager = await Api.Projects(nina).SaveSettingsRawAsync(World.Alpha, change, Cancellation);
        await grants.RevokeRawAsync(added.Id, Cancellation);
        var fallenBack = await Api.Projects(nina).SaveSettingsRawAsync(World.Alpha, change, Cancellation);
        var stillWorks = await Api.Cases(nina).UpdateJsonRawAsync(
            World.Alpha, testCase.Id, CaseBody.Delta("Edited by Nina"), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(withNone.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), withNone.Content);
            Assert.That(asMember.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), asMember.Content);
            Assert.That(asManager.StatusCode, Is.EqualTo(HttpStatusCode.OK), asManager.Content);
            Assert.That(fallenBack.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), fallenBack.Content);
            Assert.That(stillWorks.StatusCode, Is.EqualTo(HttpStatusCode.OK), stillWorks.Content);
        });
    }

    [TestCaseSource(nameof(RefusedManagerGrants))]
    [Category("AC10"), Category("TP-026"), Category("TC-ROLE-032")]
    public async Task Should_Answer400OnRoleId_When_ManagerIsGrantedToATeamOrOnEveryProject(Func<Guid, Guid, Guid, RoleAssignmentInput> grant)
    {
        var floaters = await Seed.TeamAsync(World.Company, "Floaters", Cancellation);
        var grantsBefore = await Access.GrantCountAsync(World.Company, Cancellation);

        var response = await Api.RoleAssignments(World.Ada.Session).GrantRawAsync(
            grant(World.Alpha, World.Nina.Id, floaters), Cancellation);

        var grantsAfter = await Access.GrantCountAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "roleId" }));
            Assert.That(grantsAfter, Is.EqualTo(grantsBefore));
        });
    }

    [TestCaseSource(nameof(AcceptedGrants))]
    [Category("AC10"), Category("TP-026"), Category("TC-ROLE-032")]
    public async Task Should_Grant_When_TheCellIsAllowed(Func<Guid, Guid, Guid, RoleAssignmentInput> grant)
    {
        var floaters = await Seed.TeamAsync(World.Company, "Floaters", Cancellation);

        var response = await Api.RoleAssignments(World.Ada.Session).GrantRawAsync(
            grant(World.Alpha, World.Nina.Id, floaters), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
    }

    [TestCaseSource(nameof(UnchangeableGrants))]
    [Category("AC10"), Category("TP-026"), Category("TP-055"), Category("TC-ROLE-073")]
    public async Task Should_Answer400OnRoleId_When_AGrantIsChangedToARoleItMayNotCarry(
        Func<Seed, TwoRolesWorld, Guid, CancellationToken, Task<Guid>> arrangeGrant, Guid role)
    {
        var floaters = await Seed.TeamAsync(World.Company, "Floaters", Cancellation);
        var grant = await arrangeGrant(Seed, World, floaters, Cancellation);

        var response = await Api.RoleAssignments(World.Ada.Session).ChangeRawAsync(grant, new RoleAssignmentChange(role), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "roleId" }));
        });
    }

    [TestCaseSource(nameof(FirstManagers))]
    [Category("AC8"), Category("TP-031"), Category("TC-ROLE-033")]
    public async Task Should_GrantManagerToTheFirstManagerAtOnce_When_AProjectIsCreated(
        Func<Seed, TwoRolesWorld, CancellationToken, Task<(Guid? Asked, Guid Expected)>> choose)
    {
        var (asked, expected) = await choose(Seed, World, Cancellation);

        var created = await Api.Projects(World.Ada.Session).CreateAsync(
            new ProjectInput(clientId: null, color: null, description: null, firstManagerId: asked, key: "EPS", name: "Epsilon"),
            HttpStatusCode.Created, Cancellation);

        var held = await Api.RoleAssignments(World.Ada.Session).ListAsync(created.Id, Cancellation);
        Assert.That(
            held.Select(grant => (grant.User?.Id, grant.Role.Id)), Is.EqualTo(new[] { ((Guid?)expected, RoleIds.Manager) }));
    }

    [TestCaseSource(nameof(NotMembers))]
    [Category("AC8"), Category("TP-056"), Category("TC-ROLE-074")]
    public async Task Should_Answer400AndCreateNothing_When_TheFirstManagerIsNotAMember(
        Func<Seed, TwoRolesSeeder, TwoRolesWorld, CancellationToken, Task<Guid>> choose)
    {
        var chosen = await choose(Seed, People, World, Cancellation);

        var response = await Api.Projects(World.Ada.Session).CreateRawAsync(
            new ProjectInput(clientId: null, color: null, description: null, firstManagerId: chosen, key: "EPS", name: "Epsilon"),
            Cancellation);

        var projects = await Api.Projects(World.Ada.Session).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "firstManagerId" }));
            Assert.That(projects.Select(project => project.Key), Does.Not.Contain("EPS"));
        });
    }

    [Test, Category("AC15"), Category("TP-036"), Category("TC-ROLE-037")]
    public async Task Should_ServeTheEightRoleNamesAndNoRetiredOne_When_RolesGrantsAndProjectsAreRead()
    {
        var ada = World.Ada.Session;

        var roles = await Api.Roles(ada).ListAsync(Cancellation);
        var everyGrant = await Api.RoleAssignments(ada).ListRawAsync(null, Cancellation);
        var projects = await Api.Projects(World.Milo.Session).ListRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                roles.Select(role => role.Name),
                Is.EquivalentTo(new[]
                {
                    "Manager", "Member", "Company Admin", "Account Manager", "Finance", "Instance Admin", "Agent", "Automation Service",
                }));
            Assert.That(everyGrant.StatusCode, Is.EqualTo(HttpStatusCode.OK), everyGrant.Content);
            Assert.That(everyGrant.Content, Does.Not.Contain("Viewer").And.Not.Contain("Test Engineer")
                .And.Not.Contain("Test Lead").And.Not.Contain("Project Manager"));
            Assert.That(projects.Content, Does.Not.Contain("Viewer").And.Not.Contain("Test Engineer")
                .And.Not.Contain("Test Lead").And.Not.Contain("Project Manager"));
        });
    }

    [TestCaseSource(typeof(ReviewedSubject), nameof(ReviewedSubject.All))]
    [Category("AC16"), Category("TP-018"), Category("TC-ROLE-029")]
    public async Task Should_Answer409AndStayInReview_When_TheSubmitterApprovesTheirOwnWork(ReviewedSubject subject)
    {
        await Content.ReviewOnAsync(authorMayApproveOwnWork: false);
        var id = await subject.SubmitAsync(Content, World.Milo);

        var approved = await subject.ApproveAsync(Api, World.Milo.Session, World.Alpha, id, Cancellation);

        var standing = await subject.StandingAsync(Api, World.Milo.Session, World.Alpha, id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(approved.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), approved.Content);
            Assert.That(ApiClient.Deserialize<Problem>(approved).Detail, Does.StartWith("You submitted this"));
            Assert.That(standing, Is.EqualTo("IN_REVIEW"));
        });
    }

    [TestCaseSource(typeof(ReviewedSubject), nameof(ReviewedSubject.All))]
    [Category("AC16"), Category("TP-018"), Category("TC-ROLE-029")]
    public async Task Should_Approve_When_TheSubmitterApprovesAndTheRuleIsOff(ReviewedSubject subject)
    {
        await Content.ReviewOnAsync(authorMayApproveOwnWork: true);
        var id = await subject.SubmitAsync(Content, World.Milo);

        var approved = await subject.ApproveAsync(Api, World.Milo.Session, World.Alpha, id, Cancellation);

        var standing = await subject.StandingAsync(Api, World.Milo.Session, World.Alpha, id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(approved.StatusCode, Is.EqualTo(HttpStatusCode.OK), approved.Content);
            Assert.That(standing, Is.EqualTo("APPROVED"));
        });
    }

    [Test, Category("AC9"), Category("TP-046"), Category("TC-ROLE-065")]
    public async Task Should_RemoveOnlyWhatNothingElseGives_When_ACompanyAdminTakesBackMemberOnEveryProject()
    {
        var owen = await People.PersonAsync(World.Company, "Owen");
        var everywhere = await Seed.CompanyGrantAsync(World.Company, RoleIds.Member, owen.Id, Cancellation);
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, owen.Id, World.Beta, Cancellation);

        var removed = await Api.RoleAssignments(World.Ada.Session).RevokeRawAsync(everywhere, Cancellation);

        var alpha = await Api.Projects(owen.Session).GetRawAsync(World.Alpha, Cancellation);
        var beta = await Api.Projects(owen.Session).SaveSettingsRawAsync(
            World.Beta, SettingsBodies.OnePeerReview(), Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(alpha.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), alpha.Content);
            Assert.That(beta.StatusCode, Is.EqualTo(HttpStatusCode.OK), beta.Content);
        });
    }
}
