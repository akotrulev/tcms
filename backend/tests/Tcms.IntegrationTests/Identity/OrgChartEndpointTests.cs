using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>GET /org-chart</c>: the people axis is the company's, the project axis is the reader's own. Every "absent" cell of
/// the redaction table is asserted on the raw body, where a name the server sends and nobody renders is still visible;
/// <c>via</c> has its DIRECT, TEAM and INHERITED arms; and the display path is swept against the authorization path in
/// both directions. Ported from <c>backend/src/test/java/com/tcms/identity/OrgChartEndpointTest.java</c>; its nested
/// groups (ThePeopleAxis, TheGaps, TheRedactedFields, TheProjectAxis, Via, Agreement, Tenancy, ContractShape) are the
/// name prefixes' subjects here, <c>Tenancy</c> renamed <c>CrossCompany_</c> so the 025 <c>~Tenancy</c> filter does not
/// catch it.
/// </summary>
/// <remarks>
/// <para>Each test has its own Northwind — a Company Admin; a Manager granted directly on Atlas and Boreal; an
/// Engineer on Atlas through the QA team only (and lead of Platform, QA's child); a Rover holding Member
/// company-wide (INHERITED); a plain Member on Atlas alone; an INVITED and a REMOVED member — and Southwind with one
/// Manager.</para>
/// <para>The Agreement sweeps asked the Java <c>ProjectAccess.canView</c>; here they ask
/// <c>GET /me/permissions?projectId=</c> with each person's own session for <c>project:read</c> — the same evaluator,
/// observed over the wire (<see cref="OrgChartAgreement"/>). The Tenancy group's two RLS arms read tables as
/// <c>tcms_app</c> with no company, which compose's Java gives the suite no connection for: they are
/// <see cref="OrgChartRowSecurityTests"/>, in process. One anonymous-<c>401</c> case is added.</para>
/// </remarks>
[TestFixture]
public sealed class OrgChartEndpointTests : ApiTest
{
    private const string BorealName = "Boreal Ledger";
    private const string BorealKey = "BOR";
    private const string SouthName = "Southwind Portal";

    private Guid north;
    private Guid atlas;
    private Guid boreal;
    private Guid southProject;
    private Guid adminId;
    private Guid leadId;
    private Guid engineerId;
    private Guid roverId;
    private Guid viewerId;
    private Guid inviteeId;
    private Guid departedId;
    private Guid outsiderId;
    private Guid qaTeam;
    private Guid grantAdmin;
    private Guid grantLeadAtlas;
    private Guid grantLeadBoreal;
    private Guid grantQaTeam;
    private Guid grantRover;
    private string leadEmail = string.Empty;
    private Dictionary<Guid, string> sessions = [];

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        north = await Seed.NamedCompanyAsync("Northwind", Cancellation);
        var south = await Seed.NamedCompanyAsync("Southwind", Cancellation);
        atlas = await Seed.NamedProjectAsync(north, "ATL", "Atlas", Cancellation);
        boreal = await Seed.NamedProjectAsync(north, BorealKey, BorealName, Cancellation);
        southProject = await Seed.NamedProjectAsync(south, "STH", SouthName, Cancellation);

        adminId = await Seed.ActiveMemberAsync(north, "chart-admin", "A. Admin", Cancellation);
        leadEmail = NewAddress("chart-lead");
        leadId = await Seed.AccountAsync(leadEmail, "L. Lead", null, Cancellation);
        await Seed.MembershipAsync(north, leadId, "L. Lead", MembershipState.Active, Cancellation);
        engineerId = await Seed.ActiveMemberAsync(north, "chart-engineer", "E. Engineer", Cancellation);
        roverId = await Seed.ActiveMemberAsync(north, "chart-rover", "R. Rover", Cancellation);
        viewerId = await Seed.ActiveMemberAsync(north, "chart-viewer", "V. Viewer", Cancellation);
        inviteeId = await Seed.LabelledAccountAsync("chart-invitee", Cancellation);
        await Seed.MembershipAsync(north, inviteeId, "I. Invitee", MembershipState.Invited, Cancellation);
        departedId = await Seed.LabelledAccountAsync("chart-departed", Cancellation);
        await Seed.MembershipAsync(north, departedId, "D. Departed", MembershipState.Removed, Cancellation);
        outsiderId = await Seed.ActiveMemberAsync(south, "chart-outsider", "O. Outsider", Cancellation);

        qaTeam = await Seed.TeamAsync(north, "QA", Cancellation);
        var platformTeam = await Seed.ChildTeamAsync(north, "Platform", qaTeam, Cancellation);
        await Seed.TeamMemberAsync(north, qaTeam, engineerId, Cancellation);
        await Seed.TeamLeadAsync(north, qaTeam, leadId, Cancellation);
        await Seed.TeamLeadAsync(north, platformTeam, engineerId, Cancellation);

        grantAdmin = await Seed.CompanyGrantAsync(north, RoleIds.CompanyAdmin, adminId, Cancellation);
        grantLeadAtlas = await Seed.ProjectGrantAsync(north, RoleIds.Manager, leadId, atlas, Cancellation);
        grantLeadBoreal = await Seed.ProjectGrantAsync(north, RoleIds.Manager, leadId, boreal, Cancellation);
        grantQaTeam = await Seed.TeamProjectGrantAsync(north, RoleIds.Member, qaTeam, atlas, Cancellation);
        grantRover = await Seed.CompanyGrantAsync(north, RoleIds.Member, roverId, Cancellation);
        await Seed.ProjectGrantAsync(north, RoleIds.Member, viewerId, atlas, Cancellation); // 034: was Viewer. A Member: every project role reads the chart, clipped to its own projects.
        await Seed.CompanyReadBaselineAsync(north, Cancellation);
        await Seed.ProjectGrantAsync(south, RoleIds.Manager, outsiderId, southProject, Cancellation);
        await Seed.CompanyReadBaselineAsync(south, Cancellation);

        sessions = new Dictionary<Guid, string>
        {
            [adminId] = await IssuedSessionAsync(adminId, north),
            [leadId] = await IssuedSessionAsync(leadId, north),
            [engineerId] = await IssuedSessionAsync(engineerId, north),
            [roverId] = await IssuedSessionAsync(roverId, north),
            [viewerId] = await IssuedSessionAsync(viewerId, north),
            [inviteeId] = await IssuedSessionAsync(inviteeId, north),
            [outsiderId] = await IssuedSessionAsync(outsiderId, south),
        };
    }

    [Test]
    public async Task ThePeopleAxis_Should_ServeTheIdentityFields_When_APlainMemberReads()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        var lead = view.Person(leadId);
        Assert.Multiple(() =>
        {
            Assert.That(lead.DisplayName, Is.EqualTo("L. Lead"));
            Assert.That(lead.Email, Is.EqualTo(leadEmail));
            Assert.That(view.PersonPropertyNames(leadId), Does.Contain("avatarUrl"));
        });
    }

    [Test]
    public async Task ThePeopleAxis_Should_ServeActiveAndInvitedAlike_When_APlainMemberReads()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.Person(leadId).Status, Is.EqualTo(OrgChartPersonStatus.ACTIVE));
            Assert.That(view.Person(inviteeId).Status, Is.EqualTo(OrgChartPersonStatus.INVITED), "onboarding is not a secret");
        });
    }

    [Test]
    public async Task ThePeopleAxis_Should_LeaveARemovedMemberOff_When_TheChartIsRead()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.That(view.PersonIds, Does.Not.Contain(departedId), "\"removed\" must not mean \"still listed, merely inert\"");
    }

    [Test]
    public async Task ThePeopleAxis_Should_ServeTeamsAsNodeRefs_When_APersonBelongsToTwo()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        var engineer = view.Person(engineerId);
        Assert.Multiple(() =>
        {
            Assert.That(engineer.Teams.Select(team => team.Name), Is.EqualTo(new[] { "Platform", "QA" }));
            Assert.That(engineer.Teams[0].Id, Is.Not.EqualTo(Guid.Empty));
            Assert.That(engineer.LeadsTeams.Select(team => team.Name), Is.EqualTo(new[] { "Platform" }));
            Assert.That(engineer.LeadsTeams, Is.SubsetOf(engineer.Teams));
        });
    }

    [Test]
    public async Task ThePeopleAxis_Should_ConferNoRole_When_APersonLeadsATeam()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        var engineer = view.Person(engineerId);
        Assert.Multiple(() =>
        {
            Assert.That(engineer.LeadsTeams.Select(team => team.Name), Is.EqualTo(new[] { "Platform" }));
            Assert.That(engineer.CompanyRoles, Is.Empty);
            Assert.That(engineer.Projects[0].RoleName, Is.EqualTo("Member"), "from the QA team's grant, not from leading Platform");
        });
    }

    [Test]
    public async Task TheGaps_Should_NameOnlyTheSystemKeys_When_AManagerAndMembersStaffTheColumn()
    {
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        var gaps = view.GapsOn(atlas);
        Assert.Multiple(() =>
        {
            Assert.That(gaps, Does.Not.Contain("release:cut"));
            Assert.That(gaps, Does.Not.Contain("project:settings"));
            Assert.That(gaps, Does.Not.Contain("project:contribute"));
            Assert.That(gaps, Does.Contain("company:create"), "SYSTEM-scope keys are a gap on every column");
            Assert.That(gaps, Does.Contain("instance:audit"));
        });
    }

    [Test]
    public async Task TheGaps_Should_NameTheManagerKeys_When_NoManagerStaffsTheColumn()
    {
        await Seed.DeleteGrantAsync(north, grantLeadBoreal, Cancellation);
        await Seed.DeleteGrantAsync(north, grantAdmin, Cancellation);

        var view = await Api.OrgChart(sessions[roverId]).GetAsync(Cancellation);

        var gaps = view.GapsOn(boreal);
        Assert.Multiple(() =>
        {
            Assert.That(gaps, Is.SupersetOf(new[] { "project:settings", "project:members", "project:audit", "release:cut", "time:approve" }));
            Assert.That(gaps, Does.Not.Contain("project:contribute"), "Rover's inherited Member still works there");
            Assert.That(gaps, Does.Not.Contain("case:create"));
        });
    }

    [Test]
    public async Task TheGaps_Should_CountNoInvitedGrantee_When_OnlyAnInviteeHoldsTheRole()
    {
        await Seed.DeleteGrantAsync(north, grantLeadBoreal, Cancellation);
        await Seed.DeleteGrantAsync(north, grantAdmin, Cancellation);
        await Seed.ProjectGrantAsync(north, RoleIds.Manager, inviteeId, boreal, Cancellation);

        var view = await Api.OrgChart(sessions[roverId]).GetAsync(Cancellation);

        Assert.That(view.GapsOn(boreal), Does.Contain("release:cut"), "an unredeemed invitation cannot cut anything");
    }

    [Test]
    public async Task TheGaps_Should_StayInsideTheReadersColumns_When_TheChartIsRead()
    {
        var view = await Api.OrgChart(sessions[leadId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.GapProjectIds, Is.SubsetOf(view.ColumnIds), "no column, no gap, no existence claim");
            Assert.That(view.Body, Does.Not.Contain(southProject.ToString("D")));
        });
    }

    [Test]
    public async Task TheGaps_Should_BeSortedByKey_When_AColumnHasSeveral()
    {
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        Assert.That(view.GapsOn(atlas), Is.Ordered.Using((IComparer<string>)StringComparer.Ordinal), "two reads are diffable");
    }

    [Test]
    public async Task TheRedactedFields_Should_ServeCompanyRoles_When_APlainMemberReads()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.Person(adminId).CompanyRoles, Is.EqualTo(new[] { "Company Admin" }));
            Assert.That(view.Person(leadId).CompanyRoles, Is.Empty);
        });
    }

    [Test]
    public async Task TheRedactedFields_Should_LeaveTheMembershipBaselineOff_When_EveryMemberHoldsIt()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.That(view.Body, Does.Not.Contain("Company Member"));
    }

    [Test]
    public async Task TheRedactedFields_Should_GiveACompanyAdminNoCell_When_TheyReachEveryColumn()
    {
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.ColumnIds, Has.Count.EqualTo(2), "so 'no cells' cannot pass by the columns being empty");
            Assert.That(view.Person(adminId).Projects, Is.Empty, "authority is not a project default");
            Assert.That(view.Person(adminId).CompanyRoles, Is.EqualTo(new[] { "Company Admin" }));
        });
    }

    [Test]
    public async Task TheRedactedFields_Should_WithholdLastLogin_When_TheReaderHoldsNoCompanyMembers()
    {
        await Seed.RecordLoginAsync(adminId, TargetNow, Cancellation);

        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.That(view.Chart.People.Select(person => person.LastLoginAt), Is.All.Null, "an administrative fact, not a directory one");
    }

    [Test]
    public async Task TheRedactedFields_Should_ServeLastLogin_When_TheReaderHoldsCompanyMembers()
    {
        await Seed.RecordLoginAsync(adminId, TargetNow, Cancellation);

        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        Assert.That(view.Person(adminId).LastLoginAt, Is.Not.Null, "the field is real, not always null");
    }

    [Test]
    public async Task TheRedactedFields_Should_CarryNoGrantId_When_TheReaderCouldRevokeThemAll()
    {
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.Body, Does.Not.Contain(grantLeadAtlas.ToString("D")));
            Assert.That(view.Body, Does.Not.Contain(grantQaTeam.ToString("D")));
            Assert.That(view.Body, Does.Not.Contain(grantRover.ToString("D")));
            Assert.That(view.Body, Does.Not.Contain(grantAdmin.ToString("D")));
        });
    }

    [Test]
    public async Task TheRedactedFields_Should_MentionNoSystemScope_When_ACompanyAdminReads()
    {
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.Body, Does.Not.Contain("Instance Admin"));
            Assert.That(view.Body, Does.Not.Contain("isSystemAdmin"));
        });
    }

    [Test]
    public async Task TheProjectAxis_Should_ServeOneColumn_When_TheReaderCanOpenOneProjectOfTwo()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.That(view.ColumnIds, Is.EqualTo(new[] { atlas }));
    }

    [Test]
    public async Task TheProjectAxis_Should_LeaveNoTraceOfTheUnreachableProject_When_TheBodyIsRead()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.Body, Does.Not.Contain(boreal.ToString("D")));
            Assert.That(view.Body, Does.Not.Contain(BorealName));
            Assert.That(view.Body, Does.Not.Contain(BorealKey));
            Assert.That(view.ColumnIds, Has.Count.EqualTo(1));
            Assert.That(view.PropertyNames(), Does.Not.Contain("hiddenProjectCount"), "a count is a name-free existence claim");
        });
    }

    [Test]
    public async Task TheProjectAxis_Should_ClipAColleaguesCellsToTheReader_When_TwoReadersDiffer()
    {
        var asViewer = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);
        var asAdmin = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(asViewer.CellProjectIds(leadId), Is.EqualTo(new[] { atlas }));
            Assert.That(asAdmin.CellProjectIds(leadId), Is.EquivalentTo(new[] { atlas, boreal }), "different matrices of the same company");
        });
    }

    [Test]
    public async Task TheProjectAxis_Should_ClipTheTeamLayerToo_When_ATeamHoldsAGrantOnAnUnreachableProject()
    {
        var asViewer = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);
        var asAdmin = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(asViewer.Body, Does.Not.Contain(BorealName));
            Assert.That(asAdmin.Chart.Teams.SelectMany(team => team.Projects).Select(project => project.ProjectName), Does.Contain("Atlas"));
        });
    }

    [Test]
    public async Task Via_Should_ReadDirect_When_AGrantNamesThePersonAndTheProject()
    {
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        var cell = view.Cell(leadId, atlas);
        Assert.Multiple(() =>
        {
            Assert.That(cell.Via, Is.EqualTo(OrgChartAssignmentVia.DIRECT));
            Assert.That(cell.RoleName, Is.EqualTo("Manager"));
            Assert.That(cell.ViaTeam, Is.Null, "viaTeam is non-null exactly when via is TEAM");
        });
    }

    [Test]
    public async Task Via_Should_ReadTeamAndNameIt_When_TheGrantIsToTheirTeam()
    {
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        var cell = view.Cell(engineerId, atlas);
        Assert.Multiple(() =>
        {
            Assert.That(cell.Via, Is.EqualTo(OrgChartAssignmentVia.TEAM));
            Assert.That(cell.RoleName, Is.EqualTo("Member"));
            Assert.That(cell.ViaTeam, Is.EqualTo(new TeamRef(qaTeam, "QA")));
        });
    }

    [Test]
    public async Task Via_Should_ReadInheritedOnEveryColumn_When_AProjectRoleIsGrantedCompanyWide()
    {
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        var rover = view.Person(roverId);
        Assert.Multiple(() =>
        {
            Assert.That(view.CellProjectIds(roverId), Is.EquivalentTo(new[] { atlas, boreal }));
            Assert.That(rover.Projects.Select(cell => cell.Via), Is.All.EqualTo(OrgChartAssignmentVia.INHERITED));
            Assert.That(rover.Projects.Select(cell => cell.RoleName), Is.All.EqualTo("Member"));
            Assert.That(rover.Projects.Select(cell => cell.ViaTeam), Is.All.Null);
        });
    }

    [Test]
    public async Task Via_Should_ReplaceTheInheritedRole_When_AGrantNamesTheProject()
    {
        await Seed.CompanyGrantAsync(north, RoleIds.Manager, roverId, Cancellation);
        await Seed.ProjectGrantAsync(north, RoleIds.Member, roverId, atlas, Cancellation); // 034: was Viewer. Member under a company-wide Manager (seeded past the API): the pair that still tells replace from union.

        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.Cell(roverId, atlas).RoleName, Is.EqualTo("Member"), "replace, not union: a weaker named grant wins");
            Assert.That(view.Cell(roverId, atlas).Via, Is.EqualTo(OrgChartAssignmentVia.DIRECT));
            Assert.That(view.Cell(roverId, boreal).RoleName, Is.EqualTo("Manager"), "replace applies per project");
            Assert.That(view.Cell(roverId, boreal).Via, Is.EqualTo(OrgChartAssignmentVia.INHERITED));
            Assert.That(view.Person(roverId).Projects, Has.Count.EqualTo(2), "one string per cell");
        });
    }

    [Test]
    public async Task Via_Should_FollowTheStrongerGrant_When_TwoGrantsNameOneProject()
    {
        await Seed.ProjectGrantAsync(north, RoleIds.Manager, engineerId, atlas, Cancellation); // 034: was Viewer. Nothing is weaker than Member now, so the direct grant is the stronger one.

        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        var cell = view.Cell(engineerId, atlas);
        Assert.Multiple(() =>
        {
            Assert.That(cell.RoleName, Is.EqualTo("Manager"));
            Assert.That(cell.Via, Is.EqualTo(OrgChartAssignmentVia.DIRECT), "the arm and the name come from one grant");
            Assert.That(cell.ViaTeam, Is.Null);
        });
    }

    [Test]
    public async Task Agreement_Should_ServeOnlyColumnsTheReaderCanOpen_When_EveryReaderIsSwept()
    {
        var agreement = new OrgChartAgreement(Api, sessions);

        var leaked = await agreement.ColumnsTheReaderCannotOpenAsync([adminId, leadId, engineerId, roverId, viewerId], Cancellation);

        Assert.That(leaked, Is.Empty, "the disclosure boundary");
    }

    [Test]
    public async Task Agreement_Should_ServeNoCellItsPersonCannotOpen_When_EveryReaderIsSwept()
    {
        var agreement = new OrgChartAgreement(Api, sessions);

        var disagreements = await agreement.CellsTheirPersonCannotOpenAsync([adminId, leadId, engineerId, roverId, viewerId], Cancellation);

        Assert.That(disagreements, Is.Empty, "the display path disagreeing with the evaluator");
    }

    [Test]
    public async Task Agreement_Should_ServeACellForEveryViewableProject_When_ThePersonHoldsNoCompanyRole()
    {
        var agreement = new OrgChartAgreement(Api, sessions);
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        var missing = await agreement.ViewableProjectsWithoutACellAsync(view, [atlas, boreal], Cancellation);

        Assert.That(missing, Is.Empty, "the direction that hides people");
    }

    [Test]
    public async Task Agreement_Should_SweepARealMatrix_When_TheChartIsReadAsAdmin()
    {
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.PersonIds, Has.Count.GreaterThanOrEqualTo(6));
            Assert.That(view.ColumnIds, Has.Count.EqualTo(2));
            Assert.That(view.CellCount, Is.GreaterThanOrEqualTo(5), "an empty chart would satisfy both sweeps");
        });
    }

    [Test]
    public async Task CrossCompany_Should_MentionNothingOfTheSibling_When_NorthsChartIsRead()
    {
        var view = await Api.OrgChart(sessions[adminId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.Body, Does.Not.Contain(outsiderId.ToString("D")));
            Assert.That(view.Body, Does.Not.Contain("O. Outsider"));
            Assert.That(view.Body, Does.Not.Contain(southProject.ToString("D")));
            Assert.That(view.Body, Does.Not.Contain(SouthName));
        });
    }

    [Test]
    public async Task CrossCompany_Should_MentionNothingOfNorth_When_SouthsChartIsRead()
    {
        var view = await Api.OrgChart(sessions[outsiderId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.Body, Does.Not.Contain(atlas.ToString("D")));
            Assert.That(view.Body, Does.Not.Contain(BorealName));
            Assert.That(view.Body, Does.Not.Contain("A. Admin"));
            Assert.That(view.PersonIds, Is.EqualTo(new[] { outsiderId }), "sees one company, and the right one");
        });
    }

    [Test]
    public async Task ContractShape_Should_HoldExactlyTheFourMembers_When_TheChartIsRead()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.That(view.PropertyNames(), Is.EquivalentTo(new[] { "teams", "people", "projects", "gaps" }));
    }

    [Test]
    public async Task ContractShape_Should_CarryEveryDeclaredProperty_When_APersonIsServed()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.That(
            view.PersonPropertyNames(engineerId),
            Is.EquivalentTo(new[] { "id", "displayName", "email", "avatarUrl", "status", "teams", "leadsTeams", "companyRoles", "projects", "lastLoginAt" }));
    }

    [Test]
    public async Task ContractShape_Should_CarryIdKeyNameAndArchived_When_AColumnIsServed()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.FirstColumnPropertyNames(), Is.EquivalentTo(new[] { "id", "key", "name", "archived" }));
            Assert.That(view.Chart.Projects[0].Key, Is.EqualTo("ATL"));
        });
    }

    [Test]
    public async Task ContractShape_Should_CarryProjectRoleViaAndTeam_When_ACellIsServed()
    {
        var view = await Api.OrgChart(sessions[viewerId]).GetAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(view.CellPropertyNames(viewerId, atlas), Is.EquivalentTo(new[] { "projectId", "roleName", "via", "viaTeam" }));
            Assert.That(view.Cell(viewerId, atlas).Via, Is.EqualTo(OrgChartAssignmentVia.DIRECT));
        });
    }

    [Test]
    public async Task ContractShape_Should_AnswerOk_When_AnyMemberReads()
    {
        var answers = await Task.WhenAll(
            new[] { adminId, leadId, engineerId, roverId, viewerId, inviteeId }
                .Select(reader => Api.OrgChart(sessions[reader]).GetRawAsync(Cancellation)));

        Assert.That(answers.Select(answer => answer.StatusCode), Is.All.EqualTo(HttpStatusCode.OK), "the chart is gated on nothing a member lacks");
    }

    [Test]
    public async Task ContractShape_Should_AnswerUnauthorized_When_TheReadIsAnonymous()
    {
        var response = await Api.OrgChart(string.Empty).GetRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
