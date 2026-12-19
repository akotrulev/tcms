using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>/role-assignments</c>, <c>/users</c>, <c>/roles</c> and <c>/teams</c> — the slice that turns a provisioned company
/// into a staffed one: a gate chosen by the payload's scope, a grant observable as sight of a project on the very next
/// request, an idempotent re-grant, and the self-lockout refusal that must roll back. Ported from
/// <c>backend/src/test/java/com/tcms/identity/RoleGrantEndpointTest.java</c>; its nested groups (Gate, Effect,
/// Idempotence, Validation, Revoking, Reads) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// <para>Each test has its own WEST (projects ALPHA and BETA; a Company Admin, a Test Lead on each project, a newcomer
/// holding nothing, a team member of "QA Chapter", every member with the baseline and a recorded sign-in) and EAST
/// (its admin and project), plus an Instance Admin with no membership anywhere. Fresh companies replace the Java's
/// <c>resetMutableRows</c>; a count is still compared as a delta where another class shares the table
/// (<c>instance_role_assignment</c>).</para>
/// <para>The Java's <c>aCompanyRoleCannotBeNarrowed</c> and <c>aCompanyRoleStillCannotBeNarrowed</c> are the same request
/// and assertion; one test carries both. The two org-chart reads (<c>GET /teams</c>) go green with B6, and every read of
/// <c>GET /projects</c> with B7 (plan 026 D16).</para>
/// </remarks>
[TestFixture]
public sealed class RoleGrantEndpointTests : ApiTest
{
    private const string Granted = "role_assignment.granted";
    private const string Revoked = "role_assignment.revoked";

    private Guid west;
    private Guid east;
    private Guid alpha;
    private Guid beta;
    private Guid eastProject;
    private Guid adminId;
    private Guid leadId;
    private Guid newcomerId;
    private Guid eastAdminId;
    private Guid qaTeam;
    private Guid grantAdmin;
    private Guid grantLead;
    private Guid grantBetaLead;
    private Guid grantEastAdmin;
    private string adminEmail = string.Empty;
    private string newcomerEmail = string.Empty;
    private string eastAdminEmail = string.Empty;
    private string operatorEmail = string.Empty;
    private string admin = string.Empty;
    private string lead = string.Empty;
    private string betaLead = string.Empty;
    private string newcomer = string.Empty;
    private string teamMember = string.Empty;
    private string eastAdmin = string.Empty;
    private string operatorSession = string.Empty;

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        west = await Seed.NamedCompanyAsync("Westwind", Cancellation);
        east = await Seed.NamedCompanyAsync("Eastwind", Cancellation);
        alpha = await Seed.NamedProjectAsync(west, "ALP", "Alpha Platform", Cancellation);
        beta = await Seed.NamedProjectAsync(west, "BET", "Beta Platform", Cancellation);
        eastProject = await Seed.NamedProjectAsync(east, "EST", "Eastwind Portal", Cancellation);
        adminEmail = NewAddress("grant-admin");
        newcomerEmail = NewAddress("grant-newcomer");
        eastAdminEmail = NewAddress("grant-east-admin");
        operatorEmail = NewAddress("grant-operator");
        adminId = await Seed.AccountAsync(adminEmail, adminEmail, null, Cancellation);
        leadId = await Seed.LabelledAccountAsync("grant-lead", Cancellation);
        var betaLeadId = await Seed.LabelledAccountAsync("grant-beta-lead", Cancellation);
        newcomerId = await Seed.AccountAsync(newcomerEmail, newcomerEmail, null, Cancellation);
        var teamMemberId = await Seed.LabelledAccountAsync("grant-team", Cancellation);
        eastAdminId = await Seed.AccountAsync(eastAdminEmail, eastAdminEmail, null, Cancellation);
        var operatorId = await Seed.AccountAsync(operatorEmail, operatorEmail, null, Cancellation);
        await Seed.InstanceAdminAsync(operatorId, Cancellation);
        await Seed.MembershipAsync(west, adminId, "A. Admin", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(west, leadId, "L. Lead", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(west, betaLeadId, "B. Lead", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(west, newcomerId, "N. Newcomer", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(west, teamMemberId, "T. Member", MembershipState.Active, Cancellation);
        await Seed.RecordLoginAsync(adminId, TargetNow, Cancellation);
        await Seed.RecordLoginAsync(leadId, TargetNow, Cancellation);
        await Seed.RecordLoginAsync(betaLeadId, TargetNow, Cancellation);
        await Seed.RecordLoginAsync(newcomerId, TargetNow, Cancellation);
        await Seed.RecordLoginAsync(teamMemberId, TargetNow, Cancellation);
        qaTeam = await Seed.TeamAsync(west, "QA Chapter", Cancellation);
        await Seed.TeamLeadAsync(west, qaTeam, teamMemberId, Cancellation);
        grantAdmin = await Seed.CompanyGrantAsync(west, RoleIds.CompanyAdmin, adminId, Cancellation);
        grantLead = await Seed.ProjectGrantAsync(west, RoleIds.Manager, leadId, alpha, Cancellation);
        grantBetaLead = await Seed.ProjectGrantAsync(west, RoleIds.Manager, betaLeadId, beta, Cancellation);
        await Seed.CompanyReadBaselineAsync(west, Cancellation);
        await Seed.MembershipAsync(east, eastAdminId, "E. Admin", MembershipState.Active, Cancellation);
        grantEastAdmin = await Seed.CompanyGrantAsync(east, RoleIds.CompanyAdmin, eastAdminId, Cancellation);
        await Seed.CompanyReadBaselineAsync(east, Cancellation);
        admin = await IssuedSessionAsync(adminId, west);
        lead = await IssuedSessionAsync(leadId, west);
        betaLead = await IssuedSessionAsync(betaLeadId, west);
        newcomer = await IssuedSessionAsync(newcomerId, west);
        teamMember = await IssuedSessionAsync(teamMemberId, west);
        eastAdmin = await IssuedSessionAsync(eastAdminId, east);
        operatorSession = await IssuedSessionAsync(operatorId, west);
    }

    [Test]
    public async Task Gate_Should_CreateWithLocation_When_ATestLeadStaffsTheirOwnProject()
    {
        var response = await Api.RoleAssignments(lead).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var created = ApiClient.Deserialize<RoleAssignment>(response);
        Assert.That(response.Headers?.FirstOrDefault(header => header.Name == "Location")?.Value,
            Is.EqualTo($"/api/v1/role-assignments/{created.Id}"));
    }

    [Test]
    public async Task Gate_Should_Refuse_When_ATestLeadStaffsAnotherProject()
    {
        var response = await Api.RoleAssignments(lead).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, beta), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "project:members on ALPHA is not project:members on BETA");
    }

    [Test]
    public async Task Gate_Should_Refuse_When_ATestLeadGrantsCompanyWide()
    {
        var response = await Api.RoleAssignments(lead).GrantRawAsync(GrantInputs.ToUser(RoleIds.CompanyAdmin, newcomerId, null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "leading one project is not company:members");
    }

    [Test]
    public async Task Gate_Should_Create_When_ACompanyAdminGrantsCompanyWide()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.CompanyAdmin, newcomerId, null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
    }

    [Test]
    public async Task Gate_Should_Create_When_ACompanyAdminStaffsAProjectTheyHoldNoGrantOn()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, beta), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), "the COMPANY term covers every project");
    }

    [Test]
    public async Task Gate_Should_Create_When_AnInstanceAdminWithNoMembershipGrants()
    {
        var response = await Api.RoleAssignments(operatorSession).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), "the SYSTEM term is not behind the company gate");
    }

    [Test]
    public async Task Gate_Should_Refuse_When_AMemberHoldingNothingGrants()
    {
        var response = await Api.RoleAssignments(newcomer).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Gate_Should_NameNoKeyAndWriteNothing_When_TheGrantIsRefused()
    {
        var before = await Access.GrantCountAsync(west, Cancellation);

        var response = await Api.RoleAssignments(lead).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, beta), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        var detail = ApiClient.Deserialize<Problem>(response).Detail;
        var granted = await Access.AuditRowsAsync(west, Granted, Cancellation);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(detail, Is.EqualTo("You do not have permission to manage access here."),
                "naming the key publishes the catalogue to the one caller not entitled to it");
            Assert.That(detail, Does.Not.Contain("project:members"));
            Assert.That(detail, Does.Not.Contain("company:members"));
            Assert.That(await Access.GrantCountAsync(west, Cancellation), Is.EqualTo(before));
            Assert.That(granted, Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_RefuseBeforeReadingThePayload_When_ATestLeadNamesAForeigner()
    {
        var response = await Api.RoleAssignments(lead).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, eastAdminId, beta), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "a 400 would be a membership probe for the caller just refused");
    }

    [Test]
    public async Task Gate_Should_AnswerUnauthorized_When_TheGrantIsAnonymous()
    {
        var response = await Api.RoleAssignments(string.Empty).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Effect_Should_ShowNoProjects_When_AMemberHasNoGrant()
    {
        Assert.That(await Api.Projects(newcomer).ListAsync(Cancellation), Is.Empty, "membership conveys zero project visibility");
    }

    [Test]
    public async Task Effect_Should_ShowExactlyTheGrantedProject_When_TheNextRequestArrives()
    {
        await Api.RoleAssignments(lead).GrantAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), HttpStatusCode.Created, Cancellation); // 034: was Viewer — B2/B3 decide

        var projects = await Api.Projects(newcomer).ListAsync(Cancellation);

        Assert.That(projects.Select(project => project.Id), Is.EqualTo(new[] { alpha }));
    }

    [Test]
    public async Task Effect_Should_ReportTheGrantedRoleAsMyRole_When_TheSubjectListsProjects()
    {
        await Api.RoleAssignments(lead).GrantAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), HttpStatusCode.Created, Cancellation);

        var projects = await Api.Projects(newcomer).ListAsync(Cancellation);

        Assert.That(projects[0].MyRole, Is.EqualTo("Test Engineer"));
    }

    [Test]
    public async Task Effect_Should_ReachTheTeamsMembers_When_ARoleIsGrantedToATeam()
    {
        var before = await Api.Projects(teamMember).ListAsync(Cancellation);

        await Api.RoleAssignments(lead).GrantAsync(GrantInputs.ToTeam(RoleIds.Member, qaTeam, alpha), HttpStatusCode.Created, Cancellation); // 034: was Viewer — B2/B3 decide

        var after = await Api.Projects(teamMember).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Empty);
            Assert.That(after.Select(project => project.Id), Is.EqualTo(new[] { alpha }));
        });
    }

    [Test]
    public async Task Effect_Should_NameTheTeamAndNoUser_When_ARoleIsGrantedToATeam()
    {
        var created = await Api.RoleAssignments(lead).GrantAsync(GrantInputs.ToTeam(RoleIds.Member, qaTeam, alpha), HttpStatusCode.Created, Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.Multiple(() =>
        {
            Assert.That(created.User, Is.Null, "ck_role_assignment_subject makes user XOR team");
            Assert.That(created.Team?.Id, Is.EqualTo(qaTeam));
            Assert.That(created.Team?.Name, Is.EqualTo("QA Chapter"));
        });
    }

    [Test]
    public async Task Effect_Should_AuditTheActorSubjectAndScope_When_AProjectGrantIsMade()
    {
        var created = await Api.RoleAssignments(lead).GrantAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), HttpStatusCode.Created, Cancellation); // 034: was Viewer — B2/B3 decide

        var recorded = await Access.AuditRowsAsync(west, Granted, Cancellation);

        Assert.That(recorded, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(recorded[0].ActorUserId, Is.EqualTo(leadId));
            Assert.That(recorded[0].TargetIds, Is.EqualTo(new[] { created.Id }));
            Assert.That(recorded[0].ProjectId, Is.EqualTo(alpha));
            Assert.That(recorded[0].Changes["userId"], Is.EqualTo(newcomerId.ToString()));
            Assert.That(recorded[0].Changes["scope"], Is.EqualTo("PROJECT"));
        });
    }

    [Test]
    public async Task Effect_Should_AuditWithNoProject_When_ACompanyWideGrantIsMade()
    {
        await Api.RoleAssignments(admin).GrantAsync(GrantInputs.ToUser(RoleIds.CompanyAdmin, newcomerId, null), HttpStatusCode.Created, Cancellation);

        var recorded = await Access.AuditRowsAsync(west, Granted, Cancellation);

        Assert.That(recorded, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(recorded[0].ProjectId, Is.Null, "a company-wide appointment belongs in no one project's history");
            Assert.That(recorded[0].Changes["scope"], Is.EqualTo("COMPANY"));
        });
    }

    [Test]
    public async Task Idempotence_Should_AnswerOkWithTheSameId_When_TheGrantIsRepeated()
    {
        var first = await Api.RoleAssignments(lead).GrantAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), HttpStatusCode.Created, Cancellation); // 034: was Viewer — B2/B3 decide

        var again = await Api.RoleAssignments(lead).GrantAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), HttpStatusCode.OK, Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(again.Id, Is.EqualTo(first.Id), "not 409: the caller's intent is already true");
    }

    [Test]
    public async Task Idempotence_Should_WriteNoSecondRow_When_TheGrantIsRepeated()
    {
        await Api.RoleAssignments(lead).GrantAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), HttpStatusCode.Created, Cancellation); // 034: was Viewer — B2/B3 decide
        var after = await Access.GrantCountAsync(west, Cancellation);

        await Api.RoleAssignments(lead).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(await Access.GrantCountAsync(west, Cancellation), Is.EqualTo(after), "two rows leave the person holding the role after a revoke");
    }

    [Test]
    public async Task Idempotence_Should_CreateASecondGrant_When_TheSameRoleIsGrantedAtAnotherScope()
    {
        var onAlpha = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), Cancellation); // 034: was Viewer — B2/B3 decide
        var onBeta = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, beta), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.Multiple(() =>
        {
            Assert.That(onAlpha.StatusCode, Is.EqualTo(HttpStatusCode.Created), onAlpha.Content);
            Assert.That(onBeta.StatusCode, Is.EqualTo(HttpStatusCode.Created), onBeta.Content);
        });
    }

    [Test]
    public async Task Validation_Should_RefuseOnUserId_When_BothAUserAndATeamAreNamed()
    {
        var response = await Api.RoleAssignments(lead).GrantRawAsync(
            new RoleAssignmentInput(alpha, RoleIds.Member, qaTeam, newcomerId), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "userId"), Is.EqualTo(new[] { "Grant the role to a person or to a team, not to both." }));
    }

    [Test]
    public async Task Validation_Should_RefuseOnUserId_When_NeitherAUserNorATeamIsNamed()
    {
        var response = await Api.RoleAssignments(lead).GrantRawAsync(new RoleAssignmentInput(alpha, RoleIds.Member, null, null), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "userId"), Is.EqualTo(new[] { "Choose a person or a team to grant the role to." }));
    }

    [Test]
    public async Task Validation_Should_SayWhereTheyLive_When_ASystemRoleIsGranted()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.InstanceAdmin, newcomerId, null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "roleId"), Is.EqualTo(new[] { "Instance-wide roles are granted by the operator, not from here." }));
    }

    [Test]
    public async Task Validation_Should_WriteNoGrantAnywhere_When_AnInstanceAdminGrantsASystemRole()
    {
        var instanceBefore = await Access.InstanceGrantCountAsync(Cancellation);
        var companyBefore = await Access.GrantCountAsync(west, Cancellation);

        var response = await Api.RoleAssignments(operatorSession).GrantRawAsync(GrantInputs.ToUser(RoleIds.InstanceAdmin, newcomerId, null), Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(await Access.InstanceGrantCountAsync(Cancellation), Is.EqualTo(instanceBefore), "a delta: every class shares this table");
            Assert.That(await Access.GrantCountAsync(west, Cancellation), Is.EqualTo(companyBefore),
                "nor did it land in role_assignment, as instance-wide power scoped to one company");
        });
    }

    [Test]
    public async Task Validation_Should_RefuseAsAnUnknownRole_When_TheMembershipBaselineIsGranted()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.CompanyMember, newcomerId, null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "roleId"), Is.EqualTo(new[] { "Choose a role." }));
    }

    [Test]
    public async Task Validation_Should_RefuseAsAnUnknownRole_When_AgentIsGrantedToAPerson()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.Agent, newcomerId, alpha), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "roleId"), Is.EqualTo(new[] { "Choose a role." }), "the refusal comes from the role row, not a hardcoded id");
    }

    [Test]
    public async Task Validation_Should_RefuseAsAnUnknownRole_When_AutomationServiceIsGrantedToAPerson()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.AutomationService, newcomerId, alpha), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "roleId"), Is.EqualTo(new[] { "Choose a role." }));
    }

    [Test]
    public async Task Validation_Should_StillRevokeIt_When_AnAutomationServiceGrantPredatesTheRule()
    {
        var legacy = await Seed.ProjectGrantAsync(west, RoleIds.AutomationService, newcomerId, alpha, Cancellation);

        var response = await Api.RoleAssignments(admin).RevokeRawAsync(legacy, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(await Access.GrantExistsAsync(west, legacy, Cancellation), Is.False, "an administrator can clean up what V41 stopped");
        });
    }

    [Test]
    public async Task Validation_Should_ListIt_When_AnAutomationServiceGrantPredatesTheRule()
    {
        var legacy = await Seed.ProjectGrantAsync(west, RoleIds.AutomationService, newcomerId, alpha, Cancellation);

        var assignments = await Api.RoleAssignments(admin).ListAsync(null, Cancellation);

        Assert.That(assignments.Select(assignment => assignment.Id), Does.Contain(legacy), "a screen must offer that Revoke");
    }

    [Test]
    public async Task Validation_Should_RefuseAndKeepIt_When_TheMembershipBaselineIsRevoked()
    {
        var baseline = await Access.BaselineGrantIdAsync(west, newcomerId, Cancellation);

        var response = await Api.RoleAssignments(admin).RevokeRawAsync(baseline, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "revoking it takes away a colleague's sight of the company");
            Assert.That(await Access.GrantExistsAsync(west, baseline, Cancellation), Is.True);
        });
    }

    [Test]
    public async Task Validation_Should_LeaveTheBaselineOffTheList_When_GrantsAreListed()
    {
        var assignments = await Api.RoleAssignments(admin).ListAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(assignments, Is.Not.Empty);
            Assert.That(assignments.Select(assignment => assignment.Role.Id), Does.Not.Contain(RoleIds.CompanyMember),
                "a baseline row would carry a Revoke the server refuses");
        });
    }

    [Test]
    public async Task Validation_Should_RefuseOnRoleId_When_ACompanyRoleIsPinnedToAProject()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.CompanyAdmin, newcomerId, alpha), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "roleId"),
            Is.EqualTo(new[] { "This role applies to the whole company, so it cannot be granted on a single project." }));
    }

    [Test]
    public async Task Validation_Should_Accept_When_AProjectRoleIsGrantedCompanyWide()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, null), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"a PROJECT role held company-wide is inherited: {response.Content}");
    }

    [Test]
    public async Task Validation_Should_RefuseOnRoleId_When_TheRoleIsUnknown()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(Ids.NewId(), newcomerId, alpha), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "roleId"), Is.EqualTo(new[] { "Choose a role." }));
    }

    [Test]
    public async Task Validation_Should_RefuseOnUserId_When_TheSubjectIsAnotherCompanysMember()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, eastAdminId, alpha), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "userId"), Is.EqualTo(new[] { "That person is not a member of this company." }),
            "the same message as a non-existent account, or this is an instance-wide directory oracle");
    }

    [Test]
    public async Task Validation_Should_GiveTheIdenticalMessage_When_TheSubjectDoesNotExist()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, Ids.NewId(), alpha), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "userId"), Is.EqualTo(new[] { "That person is not a member of this company." }));
    }

    [Test]
    public async Task Validation_Should_RefuseOnTeamId_When_TheTeamIsAnotherCompanys()
    {
        var response = await Api.RoleAssignments(eastAdmin).GrantRawAsync(GrantInputs.ToTeam(RoleIds.Member, qaTeam, eastProject), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "teamId"), Is.EqualTo(new[] { "That team does not exist in this company." }));
    }

    [Test]
    public async Task Validation_Should_AnswerNotFound_When_TheProjectDoesNotExist()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, Ids.NewId()), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Validation_Should_AnswerTheSameNotFound_When_TheProjectIsAnotherCompanys()
    {
        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, eastProject), Cancellation); // 034: was Viewer — B2/B3 decide

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 403 would be an oracle for another client's tenancy");
    }

    [Test]
    public async Task Validation_Should_WriteNoRowAndNoAudit_When_TheGrantIsRefused()
    {
        var before = await Access.GrantCountAsync(west, Cancellation);

        var response = await Api.RoleAssignments(admin).GrantRawAsync(GrantInputs.ToUser(RoleIds.CompanyAdmin, newcomerId, alpha), Cancellation);

        var granted = await Access.AuditRowsAsync(west, Granted, Cancellation);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(await Access.GrantCountAsync(west, Cancellation), Is.EqualTo(before));
            Assert.That(granted, Is.Empty);
        });
    }

    [Test]
    public async Task Revoking_Should_TakeTheProjectAway_When_TheGrantIsRevoked()
    {
        var created = await Api.RoleAssignments(lead).GrantAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), HttpStatusCode.Created, Cancellation); // 034: was Viewer — B2/B3 decide
        var before = await Api.Projects(newcomer).ListAsync(Cancellation);

        var response = await Api.RoleAssignments(lead).RevokeRawAsync(created.Id, Cancellation);

        var after = await Api.Projects(newcomer).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(before.Select(project => project.Id), Is.EqualTo(new[] { alpha }));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(after, Is.Empty, "permissions are read on every request, so a revoke holds on the next one");
        });
    }

    [Test]
    public async Task Revoking_Should_AnswerNoContent_When_TheGrantIsNotThere()
    {
        var response = await Api.RoleAssignments(admin).RevokeRawAsync(Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
    }

    [Test]
    public async Task Revoking_Should_AnswerNoContentTwice_When_TheRevokeIsRepeated()
    {
        var created = await Api.RoleAssignments(lead).GrantAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), HttpStatusCode.Created, Cancellation); // 034: was Viewer — B2/B3 decide

        var first = await Api.RoleAssignments(lead).RevokeRawAsync(created.Id, Cancellation);
        var second = await Api.RoleAssignments(lead).RevokeRawAsync(created.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "a double-click ends where the caller asked");
        });
    }

    [Test]
    public async Task Revoking_Should_AnswerNoContentAndTouchNothing_When_TheGrantIsAnotherCompanys()
    {
        var response = await Api.RoleAssignments(admin).RevokeRawAsync(grantEastAdmin, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "indistinguishable from absent");
            Assert.That(await Access.GrantExistsAsync(east, grantEastAdmin, Cancellation), Is.True, "EAST's admin still holds their grant");
        });
    }

    [Test]
    public async Task Revoking_Should_Refuse_When_ATestLeadRevokesOnAnotherProject()
    {
        var response = await Api.RoleAssignments(lead).RevokeRawAsync(grantBetaLead, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "the revoke gate is the grant gate");
            Assert.That(await Access.GrantExistsAsync(west, grantBetaLead, Cancellation), Is.True);
        });
    }

    [Test]
    public async Task Revoking_Should_Refuse_When_ATestLeadRevokesACompanyWideGrant()
    {
        var response = await Api.RoleAssignments(lead).RevokeRawAsync(grantAdmin, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Revoking_Should_RefuseOnAssignmentId_When_ATestLeadRevokesTheirOwnLeadGrant()
    {
        var response = await Api.RoleAssignments(lead).RevokeRawAsync(grantLead, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "assignmentId"), Has.Count.EqualTo(1).And.Exactly(1).Contains("lock you out"));
    }

    [Test]
    public async Task Revoking_Should_RollTheDeleteAndItsAuditBack_When_TheLockoutIsRefused()
    {
        await Api.RoleAssignments(lead).RevokeRawAsync(grantLead, Cancellation);

        var granted = await Access.AuditRowsAsync(west, Granted, Cancellation);
        var revoked = await Access.AuditRowsAsync(west, Revoked, Cancellation);
        var projects = await Api.Projects(lead).ListAsync(Cancellation);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await Access.GrantExistsAsync(west, grantLead, Cancellation), Is.True, "the response said 400 and the grant is gone");
            Assert.That(granted.Concat(revoked).ToList(), Is.Empty, "an audit entry for a revoke that did not happen is worse than none");
            Assert.That(projects.Select(project => project.Id), Is.EqualTo(new[] { alpha }));
        });
    }

    [Test]
    public async Task Revoking_Should_RefuseAndKeepIt_When_ACompanyAdminRevokesTheirOwnCompanyGrant()
    {
        var response = await Api.RoleAssignments(admin).RevokeRawAsync(grantAdmin, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(await Access.GrantExistsAsync(west, grantAdmin, Cancellation), Is.True);
        });
    }

    [Test]
    public async Task Revoking_Should_RemoveIt_When_ACompanyAdminRevokesARedundantGrantOfTheirOwn()
    {
        var extra = await Api.RoleAssignments(admin).GrantAsync(GrantInputs.ToUser(RoleIds.Member, adminId, alpha), HttpStatusCode.Created, Cancellation);

        var response = await Api.RoleAssignments(admin).RevokeRawAsync(extra.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "the refusal is about capability, not ownership");
    }

    [Test]
    public async Task Revoking_Should_RevokeAnything_When_AnInstanceAdminAsks()
    {
        var response = await Api.RoleAssignments(operatorSession).RevokeRawAsync(grantLead, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "the SYSTEM term survives it");
    }

    [Test]
    public async Task Revoking_Should_TakeTheProjectAway_When_ACompanyAdminRevokesSomebodyElsesGrant()
    {
        var response = await Api.RoleAssignments(admin).RevokeRawAsync(grantLead, Cancellation);

        var projects = await Api.Projects(lead).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(projects, Is.Empty);
        });
    }

    [Test]
    public async Task Revoking_Should_AuditTheActorAndTheGrant_When_AGrantIsRevoked()
    {
        var response = await Api.RoleAssignments(admin).RevokeRawAsync(grantLead, Cancellation);

        var recorded = await Access.AuditRowsAsync(west, Revoked, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        Assert.That(recorded, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(recorded[0].TargetIds, Is.EqualTo(new[] { grantLead }));
            Assert.That(recorded[0].ActorUserId, Is.EqualTo(adminId));
        });
    }

    [Test]
    public async Task Reads_Should_ListThisCompanysMembersOnly_When_TheDirectoryIsRead()
    {
        var emails = (await Api.Users(admin).ListAsync(Cancellation)).Select(user => user.Email).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(emails, Is.SupersetOf(new[] { adminEmail, newcomerEmail }));
            Assert.That(emails, Does.Not.Contain(eastAdminEmail), "app_user has no RLS; the list is driven from company_membership");
            Assert.That(emails, Does.Not.Contain(operatorEmail));
        });
    }

    [Test]
    public async Task Reads_Should_NameTheMembershipNotTheAccount_When_TheDirectoryIsRead()
    {
        var directory = await Api.Users(admin).ListAsync(Cancellation);

        Assert.That(directory.Single(user => user.Id == newcomerId).DisplayName, Is.EqualTo("N. Newcomer"));
    }

    [Test]
    public async Task Reads_Should_WithholdLastLoginAt_When_TheCallerLacksCompanyMembers()
    {
        var asLead = await Api.Users(lead).ListAsync(Cancellation);
        var asAdmin = await Api.Users(admin).ListAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(asLead.Select(user => user.LastLoginAt), Is.All.Null, "when somebody last signed in is an administrative fact");
            Assert.That(asAdmin, Is.Not.Empty);
        });
    }

    [Test]
    public async Task Reads_Should_ListTenRolesWithAgentAndWithoutTheBaseline_When_TheCatalogueIsRead()
    {
        var roles = await Api.Roles(lead).ListAsync(Cancellation);

        var instanceAdmin = roles.Single(role => role.Name == "Instance Admin");
        Assert.Multiple(() =>
        {
            Assert.That(roles, Has.Count.EqualTo(10), "eleven rows exist; Company Member is the one filtered");
            Assert.That(roles.Select(role => role.Name), Does.Not.Contain("Company Member"), "granted by joining, never chosen");
            Assert.That(roles.Select(role => role.Name), Does.Contain("Agent"), "the token-issue form chooses it");
            Assert.That(instanceAdmin.Scope, Is.EqualTo("SYSTEM"));
            Assert.That(instanceAdmin.Permissions, Does.Not.Contain("*"), "no wildcard sentinel");
            Assert.That(instanceAdmin.Permissions, Is.SupersetOf(new[] { "company:create", "case:read" }));
        });
    }

    [Test]
    public async Task Reads_Should_RenderTheTeamAndItsMembers_When_TheOrgChartIsRead()
    {
        var team = (await Api.Teams(admin).ListAsync(Cancellation))[0];

        Assert.Multiple(() =>
        {
            Assert.That(team.Name, Is.EqualTo("QA Chapter"));
            Assert.That(team.Members, Has.Count.EqualTo(1));
            Assert.That(team.Leads, Has.Count.EqualTo(1));
            Assert.That(team.Members[0].DisplayName, Is.EqualTo("T. Member"));
        });
    }

    [Test]
    public async Task Reads_Should_FilterTheTeamsProjectsToTheReadersSight_When_TheOrgChartIsRead()
    {
        await Api.RoleAssignments(admin).GrantAsync(GrantInputs.ToTeam(RoleIds.Member, qaTeam, beta), HttpStatusCode.Created, Cancellation); // 034: was Viewer — B2/B3 decide

        var asBetaLead = (await Api.Teams(betaLead).ListAsync(Cancellation))[0];
        var asAlphaLead = (await Api.Teams(lead).ListAsync(Cancellation))[0];

        Assert.Multiple(() =>
        {
            Assert.That(asBetaLead.Projects, Has.Count.EqualTo(1));
            Assert.That(asAlphaLead.Projects, Is.Empty, "BETA's name must not reach a reader with no sight of it");
        });
    }

    [Test]
    public async Task Reads_Should_ShowACompanyAdminEveryGrant_When_GrantsAreListed()
    {
        var ids = (await Api.RoleAssignments(admin).ListAsync(null, Cancellation)).Select(assignment => assignment.Id);

        Assert.That(ids, Is.SupersetOf(new[] { grantAdmin, grantLead, grantBetaLead }));
    }

    [Test]
    public async Task Reads_Should_ShowATestLeadOnlyTheGrantsOnTheirProject_When_GrantsAreListed()
    {
        var ids = (await Api.RoleAssignments(lead).ListAsync(null, Cancellation)).Select(assignment => assignment.Id);

        Assert.That(ids, Is.EqualTo(new[] { grantLead }), "exactly what the caller could revoke");
    }

    [Test]
    public async Task Reads_Should_NarrowTheList_When_AProjectIdIsGiven()
    {
        var ids = (await Api.RoleAssignments(admin).ListAsync(beta, Cancellation)).Select(assignment => assignment.Id);

        Assert.That(ids, Is.EqualTo(new[] { grantBetaLead }));
    }

    [Test]
    public async Task Reads_Should_AnswerAnEmptyList_When_TheFilterNamesAProjectTheCallerCannotAdminister()
    {
        var assignments = await Api.RoleAssignments(admin).ListAsync(eastProject, Cancellation);

        Assert.That(assignments, Is.Empty, "[] and not 404");
    }

    [Test]
    public async Task Reads_Should_ShowNoGrants_When_AMemberHoldsNothing()
    {
        Assert.That(await Api.RoleAssignments(newcomer).ListAsync(null, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Reads_Should_ShowEastNoneOfWestsPeopleOrGrants_When_EastReads()
    {
        await Api.RoleAssignments(admin).GrantAsync(GrantInputs.ToUser(RoleIds.Member, newcomerId, alpha), HttpStatusCode.Created, Cancellation); // 034: was Viewer — B2/B3 decide

        var grants = await Api.RoleAssignments(eastAdmin).ListAsync(null, Cancellation);
        var people = await Api.Users(eastAdmin).ListAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(grants.Select(assignment => assignment.Id), Is.EqualTo(new[] { grantEastAdmin }));
            Assert.That(people.Select(user => user.Email), Is.EqualTo(new[] { eastAdminEmail }));
        });
    }
}
