using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// The project endpoints — the second gate as an answer to a request. Membership conveys no project; a grant reveals
/// its own project only, directly or through a team; a COMPANY-scope grant covers every project of that company and
/// nothing of another; an unreachable project is <c>404</c> with no body, never <c>403</c>; the wire shape is the
/// contract's; archiving and colour need <c>project:settings</c>, are idempotent, and archiving marks rather than locks.
/// Ported from <c>backend/src/test/java/com/tcms/project/ProjectEndpointTest.java</c>; its nested groups (GrantGate,
/// CompanyGate, NotFoundNotForbidden, Projection, Archiving, Colouring) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// <para>The fixture is the Java's hostile one, fresh per test: Northwind and Southwind each own a project keyed
/// <c>OLB</c> and called "Online Banking", so only an id proves scoping; North also has "Mobile App" (reached through a
/// team grant) and the archived "Retired Platform". Personas: a Test Lead on North's banking project, a member with no
/// grant, North's Company Admin, a Test Engineer of South, a team member, and a member holding Viewer directly and Test
/// Lead through a second team on one project. Cases: 3 live and 2 soft-deleted in North's banking, 1 soft-deleted in
/// Mobile, 7 live in South's banking. CompanyGate is <c>CrossCompany_</c> and NotFoundNotForbidden <c>Unreachable_</c>.</para>
/// <para>Not ported: <c>Projection.companyScopeIsExcludedByTheQueryNotByAccident</c>, whose subject is a predicate of
/// the Java <c>RoleAssignmentRepository.findProjectRoleNames</c> query; its observable is the Company Admin's
/// <c>myRole: null</c>, asserted by <c>Projection_Should_ServeANullRole…</c>.</para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ProjectEndpointTests : BothBackendsTest
{
    private static readonly string[] NorthByName = ["Mobile App", "Online Banking", "Retired Platform"];

    private Guid north;
    private Guid south;
    private Guid northBanking;
    private Guid northMobile;
    private Guid northArchived;
    private Guid southBanking;
    private string lead = string.Empty;
    private string noGrant = string.Empty;
    private string admin = string.Empty;
    private string southerner = string.Empty;
    private string teamMember = string.Empty;
    private string dual = string.Empty;

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        north = await Seed.NamedCompanyAsync("Northwind", Cancellation);
        south = await Seed.NamedCompanyAsync("Southwind", Cancellation);
        northBanking = await Seed.DescribedProjectAsync(north, "OLB", "Online Banking", "north marker", false, Cancellation);
        northMobile = await Seed.DescribedProjectAsync(north, "MOB", "Mobile App", null, false, Cancellation);
        northArchived = await Seed.DescribedProjectAsync(north, "OLD", "Retired Platform", null, true, Cancellation);
        southBanking = await Seed.DescribedProjectAsync(south, "OLB", "Online Banking", "south marker", false, Cancellation);

        var leadId = await Seed.ActiveMemberAsync(north, "projects-lead", "L. Lead", Cancellation);
        var noGrantId = await Seed.ActiveMemberAsync(north, "projects-nogrant", "N. Grant", Cancellation);
        var adminId = await Seed.ActiveMemberAsync(north, "projects-admin", "A. Admin", Cancellation);
        var teamMemberId = await Seed.ActiveMemberAsync(north, "projects-team", "T. Member", Cancellation);
        var dualId = await Seed.ActiveMemberAsync(north, "projects-dual", "D. Both", Cancellation);
        var southernerId = await Seed.ActiveMemberAsync(south, "projects-south", "S. Engineer", Cancellation);

        var qaTeam = await Seed.TeamAsync(north, "QA", Cancellation);
        var leadsTeam = await Seed.TeamAsync(north, "Leads", Cancellation);
        await Seed.TeamMemberAsync(north, qaTeam, teamMemberId, Cancellation);
        await Seed.TeamMemberAsync(north, leadsTeam, dualId, Cancellation);

        await Seed.ProjectGrantAsync(north, RoleIds.TestLead, leadId, northBanking, Cancellation);
        await Seed.CompanyGrantAsync(north, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.TeamProjectGrantAsync(north, RoleIds.TestEngineer, qaTeam, northMobile, Cancellation);
        await Seed.ProjectGrantAsync(north, RoleIds.Viewer, dualId, northBanking, Cancellation);
        await Seed.TeamProjectGrantAsync(north, RoleIds.TestLead, leadsTeam, northBanking, Cancellation);
        await Seed.ProjectGrantAsync(south, RoleIds.TestEngineer, southernerId, southBanking, Cancellation);

        await Seed.CasesAsync(north, northBanking, "NB", 3, 2, Cancellation);
        await Seed.CasesAsync(north, northMobile, "NM", 0, 1, Cancellation);
        await Seed.CasesAsync(south, southBanking, "SB", 7, 0, Cancellation);

        lead = await IssuedSessionAsync(leadId, north);
        noGrant = await IssuedSessionAsync(noGrantId, north);
        admin = await IssuedSessionAsync(adminId, north);
        teamMember = await IssuedSessionAsync(teamMemberId, north);
        dual = await IssuedSessionAsync(dualId, north);
        southerner = await IssuedSessionAsync(southernerId, south);
    }

    [Test]
    public async Task GrantGate_Should_ListNothing_When_AMemberHoldsNoGrant()
    {
        var listed = await Api.Projects(noGrant).ListAsync(Cancellation);

        Assert.That(listed, Is.Empty, "company membership conveys authentication and zero project visibility");
    }

    [Test]
    public async Task GrantGate_Should_ListAllThreeByName_When_TheCompanyAdminAsks()
    {
        var listed = await Api.Projects(admin).ListAsync(Cancellation);

        Assert.That(listed.Select(project => project.Name), Is.EqualTo(NorthByName), "the fixture is real: the projects exist");
    }

    [Test]
    public async Task GrantGate_Should_ListOnlyTheGrantedProject_When_ALeadHoldsOneGrant()
    {
        var listed = await Api.Projects(lead).ListAsync(Cancellation);

        Assert.That(listed.Select(project => project.Id), Is.EqualTo(new[] { northBanking }));
    }

    [Test]
    public async Task GrantGate_Should_ListOnlyTheTeamsProject_When_TheGrantIsThroughATeam()
    {
        var listed = await Api.Projects(teamMember).ListAsync(Cancellation);

        Assert.That(listed.Select(project => project.Id), Is.EqualTo(new[] { northMobile }));
    }

    [Test]
    public async Task GrantGate_Should_ListEveryProject_When_TheGrantIsCompanyScoped()
    {
        var listed = await Api.Projects(admin).ListAsync(Cancellation);

        Assert.That(listed, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task CrossCompany_Should_ListOnlySouthsProject_When_BothShareKeyAndName()
    {
        var listed = await Api.Projects(southerner).ListAsync(Cancellation);

        Assert.That(listed.Select(project => project.Id), Is.EqualTo(new[] { southBanking }), "the name proves nothing here; the id does");
    }

    [Test]
    public async Task CrossCompany_Should_AnswerNotFound_When_NorthsAdminAsksForSouthsProject()
    {
        var response = await Api.Projects(admin).GetRawAsync(southBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a COMPANY grant covers its own company only");
    }

    [Test]
    public async Task CrossCompany_Should_CountOnlyTheCallersCases_When_BothCompaniesHaveCasesUnderOneKey()
    {
        var southern = await Api.Projects(southerner).GetAsync(southBanking, Cancellation);
        var northern = await Api.Projects(lead).GetAsync(northBanking, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(southern.CaseCount, Is.EqualTo(7), "South's");
            Assert.That(northern.CaseCount, Is.EqualTo(3), "North's");
        });
    }

    [Test]
    public async Task Unreachable_Should_AnswerNotFound_When_TheProjectIsUngrantedInTheCallersCompany()
    {
        var response = await Api.Projects(lead).GetRawAsync(northMobile, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "403 would confirm the id names a real project");
    }

    [Test]
    public async Task Unreachable_Should_AnswerAlike_When_TheProjectIsUngrantedForeignOrAbsent()
    {
        var ungranted = await Api.Projects(lead).GetRawAsync(northMobile, Cancellation);
        var foreign = await Api.Projects(lead).GetRawAsync(southBanking, Cancellation);
        var absent = await Api.Projects(lead).GetRawAsync(Ids.NewId(), Cancellation);

        Assert.That(
            new[] { ungranted.StatusCode, foreign.StatusCode, absent.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound }),
            "told apart, the answer probes another client's tenancy");
    }

    [Test]
    public async Task Unreachable_Should_CarryNoBody_When_TheAnswerIsNotFound()
    {
        var foreign = await Api.Projects(lead).GetRawAsync(southBanking, Cancellation);
        var absent = await Api.Projects(lead).GetRawAsync(Ids.NewId(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), foreign.Content);
            Assert.That(foreign.Content, Is.Empty, "a 404 that explains itself is still an oracle");
            Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), absent.Content);
            Assert.That(absent.Content, Is.Empty);
        });
    }

    [Test]
    public async Task Unreachable_Should_AnswerOk_When_TheProjectIsGranted()
    {
        var response = await Api.Projects(lead).GetRawAsync(northBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the 404s are the gate, not a broken route");
    }

    [Test]
    public async Task Projection_Should_ServeNoCompanyId_When_TheProjectIsReadOrListed()
    {
        var detail = await Api.Projects(lead).GetRawAsync(northBanking, Cancellation);
        var list = await Api.Projects(admin).ListRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(detail.StatusCode, Is.EqualTo(HttpStatusCode.OK), detail.Content);
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.OK), list.Content);
        });
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(detail.Content!).Names(), Does.Not.Contain("companyId"), "detail");
            Assert.That(new ServedJson(list.Content!).ItemNames(), Does.Not.Contain("companyId"), "list");
        });
    }

    [Test]
    public async Task Projection_Should_ServeEveryRequiredField_When_ALeadReadsTheProject()
    {
        var response = await Api.Projects(lead).GetRawAsync(northBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var project = ApiClient.Deserialize<Tcms.Http.Contract.Project>(response);
        Assert.Multiple(() =>
        {
            Assert.That(
                new ServedJson(response.Content!).Names(),
                Is.SupersetOf(new[] { "id", "key", "name", "archived", "caseCount", "color", "myRole" }),
                "Project's required list in openapi.yaml");
            Assert.That(project.Key, Is.EqualTo("OLB"));
            Assert.That(project.Archived, Is.False);
        });
    }

    [Test]
    public async Task Projection_Should_NameTheProjectRole_When_TheGrantIsDirectOrThroughATeam()
    {
        var direct = await Api.Projects(lead).GetAsync(northBanking, Cancellation);
        var throughATeam = await Api.Projects(teamMember).GetAsync(northMobile, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(direct.MyRole, Is.EqualTo("Test Lead"));
            Assert.That(throughATeam.MyRole, Is.EqualTo("Test Engineer"), "a team's role is still the caller's role on the project");
        });
    }

    [Test]
    public async Task Projection_Should_ServeANullRole_When_TheOnlyGrantIsCompanyScoped()
    {
        var response = await Api.Projects(admin).GetRawAsync(northBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(new ServedJson(response.Content!).NullNames(), Does.Contain("myRole"), "the role on this PROJECT; a company grant names none");
    }

    [Test]
    public async Task Projection_Should_ShowTheStrongerRole_When_TwoGrantsReachOneProject()
    {
        var project = await Api.Projects(dual).GetAsync(northBanking, Cancellation);

        Assert.That(project.MyRole, Is.EqualTo("Test Lead"), "Viewer directly, Test Lead through a team: the stronger is shown");
    }

    [Test]
    public async Task Projection_Should_CountOnlyLiveCases_When_SomeAreSoftDeleted()
    {
        var project = await Api.Projects(lead).GetAsync(northBanking, Cancellation);

        Assert.That(project.CaseCount, Is.EqualTo(3), "3 live, 2 soft-deleted");
    }

    [Test]
    public async Task Projection_Should_ServeZeroNotNull_When_TheProjectHasNoLiveCase()
    {
        var response = await Api.Projects(teamMember).GetRawAsync(northMobile, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(response.Content!).NullNames(), Does.Not.Contain("caseCount"));
            Assert.That(ApiClient.Deserialize<Tcms.Http.Contract.Project>(response).CaseCount, Is.Zero);
        });
    }

    [Test]
    public async Task Projection_Should_ListAndMarkTheArchivedProject_When_ItIsArchived()
    {
        var listed = await Api.Projects(admin).ListAsync(Cancellation);

        Assert.That(
            listed.Where(project => project.Id == northArchived).Select(project => project.Archived),
            Is.EqualTo(new[] { true }),
            "listed and marked; omitting it makes it unreachable rather than marked");
    }

    [Test]
    public async Task Projection_Should_ServeDescriptionAsNull_When_TheProjectHasNone()
    {
        var response = await Api.Projects(teamMember).GetRawAsync(northMobile, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(new ServedJson(response.Content!).NullNames(), Does.Contain("description"), "present as null, not dropped");
    }

    [Test]
    public async Task Projection_Should_OrderTheListByName_When_TheAdminLists()
    {
        var listed = await Api.Projects(admin).ListAsync(Cancellation);

        Assert.That(listed.Select(project => project.Name), Is.EqualTo(NorthByName));
    }

    [Test]
    public async Task Archiving_Should_ArchiveAndStampTheColumn_When_ALeadArchivesTheirProject()
    {
        var archived = await Api.Projects(lead).ArchiveAsync(northBanking, new ProjectArchiveInput(true), HttpStatusCode.OK, Cancellation);

        var archivedAt = await ProjectRows.ArchivedAtAsync(north, northBanking, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(archived.Archived, Is.True);
            Assert.That(archivedAt, Is.Not.Null, "the column holds a timestamp");
        });
    }

    [Test]
    public async Task Archiving_Should_AnswerTheShapeTheDetailServes_When_TheProjectIsArchived()
    {
        var written = await Api.Projects(lead).ArchiveAsync(northBanking, new ProjectArchiveInput(true), HttpStatusCode.OK, Cancellation);
        var read = await Api.Projects(lead).GetAsync(northBanking, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(read), "one assembler for the write and the next GET");
            Assert.That(written.CaseCount, Is.EqualTo(3), "three live cases were seeded");
            Assert.That(written.MyRole, Is.EqualTo("Test Lead"));
        });
    }

    [Test]
    public async Task Archiving_Should_ClearTheStampAndAuditBothActs_When_ArchivedThenRestored()
    {
        await Api.Projects(lead).ArchiveAsync(northBanking, new ProjectArchiveInput(true), HttpStatusCode.OK, Cancellation);
        var back = await Api.Projects(lead).ArchiveAsync(northBanking, new ProjectArchiveInput(false), HttpStatusCode.OK, Cancellation);

        var archivedAt = await ProjectRows.ArchivedAtAsync(north, northBanking, Cancellation);
        var actions = await ProjectRows.AuditActionsAsync(north, northBanking, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(back.Archived, Is.False);
            Assert.That(archivedAt, Is.Null, "un-archiving clears the timestamp");
            Assert.That(actions, Is.EqualTo(new[] { "project.archived", "project.unarchived" }));
        });
    }

    [Test]
    public async Task Archiving_Should_WriteNothing_When_TheProjectIsAlreadyArchived()
    {
        var before = await ProjectRows.ArchivedAtAsync(north, northArchived, Cancellation);

        var response = await Api.Projects(admin).ArchiveRawAsync(northArchived, new ProjectArchiveInput(true), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var after = await ProjectRows.ArchivedAtAsync(north, northArchived, Cancellation);
        var actions = await ProjectRows.AuditActionsAsync(north, northArchived, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Tcms.Http.Contract.Project>(response).Archived, Is.True);
            Assert.That(after, Is.EqualTo(before), "a retirement is not re-dated");
            Assert.That(actions, Is.Empty, "a repeated click buries nothing");
        });
    }

    [Test]
    public async Task Archiving_Should_StillAcceptWrites_When_TheProjectIsArchived()
    {
        await Api.Projects(admin).ArchiveAsync(northBanking, new ProjectArchiveInput(true), HttpStatusCode.OK, Cancellation);

        var response = await Api.Projects(admin).UpdateSettingsRawAsync(
            northBanking,
            new ProjectSettingsUpdate(false, EditAfterApproval.RE_REVIEW, false, 1, true, null, null, false, false, null),
            Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"a mark, not a lock: {response.Content}");
    }

    [Test]
    public async Task Archiving_Should_RefuseNamingTheMissingPermission_When_ATestEngineerArchives()
    {
        var response = await Api.Projects(teamMember).ArchiveRawAsync(northMobile, new ProjectArchiveInput(true), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        var archivedAt = await ProjectRows.ArchivedAtAsync(north, northMobile, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Permission, Is.EqualTo("project:settings"), "005 C1a: the key the caller lacks");
            Assert.That(problem.Scope, Is.EqualTo(ProblemScope.PROJECT));
            Assert.That(archivedAt, Is.Null, "nothing moves");
        });
    }

    [Test]
    public async Task Archiving_Should_AnswerNotFound_When_TheCallerCannotSeeTheProject()
    {
        var ungranted = await Api.Projects(noGrant).ArchiveRawAsync(northBanking, new ProjectArchiveInput(true), Cancellation);
        var foreign = await Api.Projects(southerner).ArchiveRawAsync(northBanking, new ProjectArchiveInput(true), Cancellation);

        Assert.That(
            new[] { ungranted.StatusCode, foreign.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.NotFound, HttpStatusCode.NotFound }),
            "never 403");
        Assert.That(await ProjectRows.ArchivedAtAsync(north, northBanking, Cancellation), Is.Null);
    }

    [Test]
    public async Task Archiving_Should_FileAFieldErrorOnArchived_When_TheFieldIsAbsent()
    {
        var response = await Api.Projects(admin).ArchiveRawAsync(northArchived, "{}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var archivedAt = await ProjectRows.ArchivedAtAsync(north, northArchived, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.FieldErrors(response, "archived"), Is.Not.Empty, response.Content);
            Assert.That(archivedAt, Is.Not.Null, "a malformed request is not 'set it to false'");
        });
    }

    [Test]
    public async Task Archiving_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Projects(string.Empty).ArchiveRawAsync(northBanking, new ProjectArchiveInput(true), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Colouring_Should_StoreAndServeTheColour_When_ALeadSetsIt()
    {
        var coloured = await Api.Projects(lead).SetColorAsync(
            northBanking, new ProjectColorUpdate(ProjectColor.Project5), HttpStatusCode.OK, Cancellation);

        var stored = await ProjectRows.ColorAsync(north, northBanking, Cancellation);
        var read = await Api.Projects(lead).GetAsync(northBanking, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(coloured.Color, Is.EqualTo(ProjectColor.Project5));
            Assert.That(stored, Is.EqualTo("project-5"));
            Assert.That(read.Color, Is.EqualTo(ProjectColor.Project5));
        });
    }

    [Test]
    public async Task Colouring_Should_WriteNoAuditRow_When_TheColourIsUnchanged()
    {
        await Api.Projects(lead).SetColorAsync(northBanking, new ProjectColorUpdate(ProjectColor.Project5), HttpStatusCode.OK, Cancellation);
        var before = await ProjectRows.AuditActionsAsync(north, northBanking, Cancellation);

        var response = await Api.Projects(lead).SetColorRawAsync(northBanking, new ProjectColorUpdate(ProjectColor.Project5), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await ProjectRows.AuditActionsAsync(north, northBanking, Cancellation), Has.Count.EqualTo(before.Count));
    }

    [Test]
    public async Task Colouring_Should_FileAFieldErrorOnColor_When_TheColourIsNotOneOfTheEight()
    {
        var response = await Api.Projects(lead).SetColorRawAsync(northBanking, """{"color": "#ff0000"}""", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var stored = await ProjectRows.ColorAsync(north, northBanking, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.FieldErrors(response, "color"), Is.Not.Empty, response.Content);
            Assert.That(stored, Is.EqualTo("project-1"), "the column is untouched");
        });
    }

    [Test]
    public async Task Colouring_Should_RefuseAndLeaveTheColumn_When_NoColourIsSent()
    {
        var response = await Api.Projects(lead).SetColorRawAsync(northBanking, "{}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(await ProjectRows.ColorAsync(north, northBanking, Cancellation), Is.EqualTo("project-1"));
    }

    [Test]
    public async Task Colouring_Should_RefuseNamingTheMissingPermission_When_ATestEngineerSetsIt()
    {
        var response = await Api.Projects(teamMember).SetColorRawAsync(northMobile, new ProjectColorUpdate(ProjectColor.Project5), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        var stored = await ProjectRows.ColorAsync(north, northMobile, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Permission, Is.EqualTo("project:settings"));
            Assert.That(stored, Is.EqualTo("project-1"), "nothing moves");
        });
    }

    [Test]
    public async Task Colouring_Should_AnswerNotFound_When_TheCallerCannotSeeTheProject()
    {
        var ungranted = await Api.Projects(noGrant).SetColorRawAsync(northBanking, new ProjectColorUpdate(ProjectColor.Project5), Cancellation);
        var foreign = await Api.Projects(southerner).SetColorRawAsync(northBanking, new ProjectColorUpdate(ProjectColor.Project5), Cancellation);

        Assert.That(
            new[] { ungranted.StatusCode, foreign.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.NotFound, HttpStatusCode.NotFound }),
            "never 403");
        Assert.That(await ProjectRows.ColorAsync(north, northBanking, Cancellation), Is.EqualTo("project-1"));
    }

    [Test]
    public async Task Colouring_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Projects(string.Empty).SetColorRawAsync(northBanking, new ProjectColorUpdate(ProjectColor.Project5), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Anonymous_Should_AnswerUnauthorized_When_TheListOrTheDetailIsAsked()
    {
        var list = await Api.Projects(string.Empty).ListRawAsync(Cancellation);
        var detail = await Api.Projects(string.Empty).GetRawAsync(northBanking, Cancellation);

        Assert.That(
            new[] { list.StatusCode, detail.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized }));
    }
}
