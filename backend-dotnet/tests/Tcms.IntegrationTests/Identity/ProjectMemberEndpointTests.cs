using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>GET /projects/{projectId}/members</c> — who can be given work on a project: everybody the evaluator says can see
/// it, however they were staffed, and nobody else. Ported from
/// <c>backend/src/test/java/com/tcms/identity/ProjectMemberEndpointTest.java</c>; its nested groups (Membership, Gate,
/// Agreement) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// <para>Each test has its own Acme, whose project is staffed four ways on purpose — directly (a Test Lead and a
/// Viewer), through a team, company-wide (a Company Admin with no project grant), and not at all — plus an invitee who
/// holds a grant and never accepted, a sibling project, and Umbra with its own Test Lead. As in the Java fixture,
/// nobody holds the membership baseline.</para>
/// <para>The Agreement group reads the project workflow and writes <c>POST /issues</c>, the tracker that plan 030 ports
/// (D3): <c>[Category("Awaits-030")]</c>. They pass on Java now. One case is added: the anonymous <c>401</c>.</para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ProjectMemberEndpointTests : BothBackendsTest
{
    private Guid project;
    private Guid otherProject;
    private Guid umbraProject;
    private Guid leadId;
    private Guid viewerId;
    private Guid noGrantId;
    private Guid viaTeamId;
    private Guid companyAdminId;
    private Guid inviteeId;
    private Guid foreignerId;
    private string lead = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;

    [SetUp]
    public async Task SeedAStaffedProject()
    {
        var acme = await Seed.CompanyAsync(Cancellation);
        var umbra = await Seed.CompanyAsync(Cancellation);
        project = await Seed.NamedProjectAsync(acme, "PMA", "Members Project", Cancellation);
        otherProject = await Seed.NamedProjectAsync(acme, "PMB", "Sibling Project", Cancellation);
        umbraProject = await Seed.NamedProjectAsync(umbra, "PMU", "Umbra Project", Cancellation);
        leadId = await Seed.AccountAsync(NewAddress("pm-lead"), "Leonora Lead", null, Cancellation);
        viewerId = await Seed.AccountAsync(NewAddress("pm-viewer"), "Val Viewer", null, Cancellation);
        noGrantId = await Seed.AccountAsync(NewAddress("pm-nogrant"), "Nell Nogrant", null, Cancellation);
        viaTeamId = await Seed.AccountAsync(NewAddress("pm-team"), "Tomas Team", null, Cancellation);
        companyAdminId = await Seed.AccountAsync(NewAddress("pm-admin"), "Ada Admin", null, Cancellation);
        inviteeId = await Seed.AccountAsync(NewAddress("pm-invitee"), "Ivan Invitee", null, Cancellation);
        foreignerId = await Seed.AccountAsync(NewAddress("pm-foreign"), "Fen Foreign", null, Cancellation);
        await Seed.MembershipAsync(acme, leadId, "L. Lead (Acme)", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, viewerId, "V. Viewer (Acme)", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, noGrantId, "N. Nogrant (Acme)", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, viaTeamId, "T. Team (Acme)", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, companyAdminId, "A. Admin (Acme)", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(acme, inviteeId, "I. Invitee (Acme)", MembershipState.Invited, Cancellation);
        var team = await Seed.TeamAsync(acme, "Payments squad", Cancellation);
        await Seed.TeamMemberAsync(acme, team, viaTeamId, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, project, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Viewer, viewerId, project, Cancellation);
        await Seed.TeamProjectGrantAsync(acme, RoleIds.TestEngineer, team, project, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, companyAdminId, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, inviteeId, project, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, project, Cancellation);
        await Seed.MembershipAsync(umbra, foreignerId, "F. Foreign (Umbra)", MembershipState.Active, Cancellation);
        await Seed.ProjectGrantAsync(umbra, RoleIds.TestLead, foreignerId, umbraProject, Cancellation);
        lead = await IssuedSessionAsync(leadId, acme);
        viewer = await IssuedSessionAsync(viewerId, acme);
        noGrant = await IssuedSessionAsync(noGrantId, acme);
    }

    [Test]
    public async Task Membership_Should_ListSomebody_When_TheyAreGrantedDirectly()
    {
        var members = await Api.Projects(lead).MembersAsync(project, Cancellation);

        Assert.That(members.Select(member => member.Id), Does.Contain(leadId));
    }

    [Test]
    public async Task Membership_Should_ListAViewer_When_AssignableIsNotWritable()
    {
        var members = await Api.Projects(lead).MembersAsync(project, Cancellation);

        Assert.That(members.Select(member => member.Id), Does.Contain(viewerId),
            "a Viewer cannot create a task and can be given one; filtering by workitem:manage is a different product");
    }

    [Test]
    public async Task Membership_Should_ListSomebody_When_TheyReachTheProjectOnlyThroughATeam()
    {
        var members = await Api.Projects(lead).MembersAsync(project, Cancellation);

        Assert.That(members.Select(member => member.Id), Does.Contain(viaTeamId), "a team's grant is a grant");
    }

    [Test]
    public async Task Membership_Should_ListACompanyAdmin_When_TheyHoldNoProjectGrantAtAll()
    {
        var members = await Api.Projects(lead).MembersAsync(project, Cancellation);

        Assert.That(members.Select(member => member.Id), Does.Contain(companyAdminId));
    }

    [Test]
    public async Task Membership_Should_LeaveOutACompanyMember_When_TheyHaveNoGrantOnThisProject()
    {
        var members = await Api.Projects(lead).MembersAsync(project, Cancellation);

        Assert.That(members.Select(member => member.Id), Does.Not.Contain(noGrantId), "membership conveys zero project visibility");
    }

    [Test]
    public async Task Membership_Should_LeaveOutAnInvitedMember_When_TheyHoldAGrantHere()
    {
        var members = await Api.Projects(lead).MembersAsync(project, Cancellation);

        Assert.That(members.Select(member => member.Id), Does.Not.Contain(inviteeId),
            "an unredeemed invitation must not become a way to be handed work");
    }

    [Test]
    public async Task Membership_Should_LeaveOutAnotherCompanysPeople_When_TheProjectIsListed()
    {
        var members = await Api.Projects(lead).MembersAsync(project, Cancellation);

        Assert.That(members.Select(member => member.Id), Does.Not.Contain(foreignerId));
    }

    [Test]
    public async Task Membership_Should_NameTheMembershipNotTheAccount_When_ListingAMember()
    {
        var members = await Api.Projects(lead).MembersAsync(project, Cancellation);

        Assert.That(members.Single(member => member.Id == leadId).DisplayName, Is.EqualTo("L. Lead (Acme)"),
            "the account says Leonora Lead; this company calls her L. Lead (Acme)");
    }

    [Test]
    public async Task Membership_Should_SortByDisplayName_When_ThePickerAsksTwice()
    {
        var members = await Api.Projects(lead).MembersAsync(project, Cancellation);

        Assert.That(members.Select(member => member.DisplayName), Is.Ordered.Using((IComparer<string>)StringComparer.Ordinal));
    }

    [Test]
    public async Task Gate_Should_AnswerNotFound_When_TheCallerHoldsNoGrantOnASiblingProject()
    {
        var response = await Api.Projects(lead).MembersRawAsync(otherProject, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "an empty list would confirm the project exists");
    }

    [Test]
    public async Task Gate_Should_AnswerNotFound_When_TheProjectIsAnotherCompanys()
    {
        var response = await Api.Projects(lead).MembersRawAsync(umbraProject, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Gate_Should_AnswerNotFound_When_TheMemberHoldsNoGrantAnywhere()
    {
        var response = await Api.Projects(noGrant).MembersRawAsync(project, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Gate_Should_LetAViewerRead_When_SeeingTheProjectIsTheWholeGate()
    {
        var response = await Api.Projects(viewer).MembersRawAsync(project, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Gate_Should_CostProjectReadAndNotProjectMembers_When_TheListIsRead()
    {
        var held = await Api.Me(viewer).PermissionKeysAsync(project, Cancellation);
        var asViewer = await Api.Projects(viewer).MembersRawAsync(project, Cancellation);
        var asNoGrant = await Api.Projects(noGrant).MembersRawAsync(project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Does.Contain("project:read"));
            Assert.That(held, Does.Not.Contain("project:members"), "so the 200 cannot be explained by a staffing grant");
            Assert.That(asViewer.StatusCode, Is.EqualTo(HttpStatusCode.OK), asViewer.Content);
            Assert.That(asNoGrant.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task Gate_Should_AnswerUnauthorized_When_AskedAnonymously()
    {
        var response = await Api.Projects(string.Empty).MembersRawAsync(project, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    [Category("Awaits-030")]
    public async Task Agreement_Should_AcceptEveryListedMemberAsAnAssignee_When_AnIssueIsCreated()
    {
        var members = await Api.Projects(lead).MembersAsync(project, Cancellation);
        var story = await Api.Issues(lead).TypeIdAsync(project, "Story", Cancellation);

        var statuses = await Api.Issues(lead).CreateAssignedToEachAsync(project, story, members.Select(member => member.Id), Cancellation);

        Assert.That(statuses.Values, Is.All.EqualTo(HttpStatusCode.Created),
            $"a listed member the create refused: {string.Join(", ", statuses.Select(status => $"{status.Key}={status.Value}"))}");
    }

    [Test]
    [Category("Awaits-030")]
    public async Task Agreement_Should_RefuseAnAssignee_When_TheyAreAbsentFromTheList()
    {
        var story = await Api.Issues(lead).TypeIdAsync(project, "Story", Cancellation);

        var statuses = await Api.Issues(lead).CreateAssignedToEachAsync(project, story, [noGrantId, inviteeId], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(statuses[noGrantId], Is.EqualTo(HttpStatusCode.BadRequest), "a member with no grant here");
            Assert.That(statuses[inviteeId], Is.EqualTo(HttpStatusCode.BadRequest), "an invitee who never accepted");
        });
    }
}
