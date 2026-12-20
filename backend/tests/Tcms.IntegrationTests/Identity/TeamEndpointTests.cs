using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>/teams</c> and its five writes: <c>company:teams</c> decides (administering a project is not it), a team
/// membership must be a company membership (a sibling company's account is refused and no row is written), and a team
/// actually confers access on the next request. Ported from
/// <c>backend/src/test/java/com/tcms/identity/TeamEndpointTest.java</c>; its nested groups (Gate, Writing, Deleting,
/// Membership, TeamGrantsReach) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// Each test has its own Northwind (a Company Admin, a Manager on Atlas, an ACTIVE member holding nothing, an INVITED
/// member, a REMOVED one) and Southwind (one member), both with the membership baseline, as the Java seeded them. The
/// Java's "another company's admin … 404" arm asserted <c>403</c> for Southwind's plain member; that literal is kept,
/// with the team checked to be still there. One anonymous-<c>401</c> case is added. The two TeamGrantsReach tests read
/// <c>GET /projects</c> and stay red until B7 (026 D17).
/// </remarks>
[TestFixture]
public sealed class TeamEndpointTests : ApiTest
{
    private Guid north;
    private Guid south;
    private Guid atlas;
    private Guid memberId;
    private Guid inviteeId;
    private Guid departedId;
    private Guid outsiderId;
    private string admin = string.Empty;
    private string lead = string.Empty;
    private string member = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        north = await Seed.NamedCompanyAsync("Northwind", Cancellation);
        south = await Seed.NamedCompanyAsync("Southwind", Cancellation);
        atlas = await Seed.NamedProjectAsync(north, "ATL", "Atlas", Cancellation);
        await Seed.NamedProjectAsync(south, "STH", "Southwind Portal", Cancellation);

        var adminId = await Seed.ActiveMemberAsync(north, "team-admin", "A. Admin", Cancellation);
        var leadId = await Seed.ActiveMemberAsync(north, "team-lead", "L. Lead", Cancellation);
        memberId = await Seed.ActiveMemberAsync(north, "team-member", "M. Member", Cancellation);
        inviteeId = await Seed.LabelledAccountAsync("team-invitee", Cancellation);
        await Seed.MembershipAsync(north, inviteeId, "I. Invitee", MembershipState.Invited, Cancellation);
        departedId = await Seed.LabelledAccountAsync("team-departed", Cancellation);
        await Seed.MembershipAsync(north, departedId, "D. Departed", MembershipState.Removed, Cancellation);
        outsiderId = await Seed.ActiveMemberAsync(south, "team-outsider", "O. Outsider", Cancellation);

        await Seed.CompanyGrantAsync(north, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.ProjectGrantAsync(north, RoleIds.Manager, leadId, atlas, Cancellation);
        await Seed.CompanyReadBaselineAsync(north, Cancellation);
        await Seed.CompanyReadBaselineAsync(south, Cancellation);

        admin = await IssuedSessionAsync(adminId, north);
        lead = await IssuedSessionAsync(leadId, north);
        member = await IssuedSessionAsync(memberId, north);
        outsider = await IssuedSessionAsync(outsiderId, south);
    }

    [Test]
    public async Task Gate_Should_CreateTheTeamWithALocation_When_ACompanyAdminAsks()
    {
        var response = await Api.Teams(admin).CreateRawAsync(new TeamInput(null, "Platform", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var created = ApiClient.Deserialize<Team>(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.Headers?.FirstOrDefault(header => header.Name == "Location")?.Value, Is.EqualTo($"/api/v1/teams/{created.Id:D}"));
            Assert.That(created.Name, Is.EqualTo("Platform"));
        });
    }

    [Test]
    public async Task Gate_Should_Refuse_When_AManagerCreates()
    {
        var response = await Api.Teams(lead).CreateRawAsync(new TeamInput(null, "Platform", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "leading a project is not owning the org chart");
    }

    [Test]
    public async Task Gate_Should_Refuse_When_APlainMemberCreates()
    {
        var response = await Api.Teams(member).CreateRawAsync(new TeamInput(null, "Platform", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Gate_Should_RefuseBeforeJudgingThePayload_When_TheBodyIsInvalid()
    {
        var response = await Api.Teams(member).CreateRawAsync(new TeamInput(null, string.Empty, null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "the gate runs before validation");
    }

    [Test]
    public async Task Gate_Should_RefuseAndKeepTheTeam_When_AnotherCompanysMemberDeletesIt()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(outsider).DeleteRawAsync(team.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await Access.TeamExistsAsync(north, team.Id, Cancellation), Is.True);
    }

    [Test]
    public async Task Gate_Should_AnswerUnauthorized_When_TheCreateIsAnonymous()
    {
        var response = await Api.Teams(string.Empty).CreateRawAsync(new TeamInput(null, "Platform", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Writing_Should_FileAFieldErrorOnName_When_TheNameIsBlank()
    {
        var response = await Api.Teams(admin).CreateRawAsync(new TeamInput(null, "   ", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "name"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Writing_Should_RefuseNamingTheStoredSpelling_When_TheNameDiffersOnlyInCase()
    {
        await Api.Teams(admin).CreateAsync(new TeamInput(null, "QA", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(admin).CreateRawAsync(new TeamInput(null, "qa", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "name").FirstOrDefault(), Does.Contain("\"QA\""), response.Content);
    }

    [Test]
    public async Task Writing_Should_AllowTheSameName_When_ItIsInAnotherCompany()
    {
        await Api.Teams(admin).CreateAsync(new TeamInput(null, "QA", null), HttpStatusCode.Created, Cancellation);

        await Seed.TeamAsync(south, "QA", Cancellation);

        Assert.That(await Access.TeamCountAsync(south, Cancellation), Is.EqualTo(1), "uniqueness is per company");
    }

    [Test]
    public async Task Writing_Should_FileAFieldErrorOnParent_When_TheParentIsAnotherCompanys()
    {
        var southern = await Seed.TeamAsync(south, "Southern", Cancellation);

        var response = await Api.Teams(admin).CreateRawAsync(new TeamInput(null, "Platform", southern), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a field error, not a 500 from the trigger");
        Assert.That(ApiClient.FieldErrors(response, "parentTeamId"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Writing_Should_AcceptTheEdit_When_ATeamKeepsItsOwnName()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(admin).UpdateRawAsync(team.Id, new TeamInput("Owns the platform", "Platform", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a team is not its own duplicate");
    }

    [Test]
    public async Task Writing_Should_MoveTheTeam_When_ItIsGivenAParent()
    {
        var parent = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Engineering", null), HttpStatusCode.Created, Cancellation);
        var child = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var moved = await Api.Teams(admin).UpdateAsync(child.Id, new TeamInput(null, "Platform", parent.Id), HttpStatusCode.OK, Cancellation);

        Assert.That(moved.ParentTeamId, Is.EqualTo(parent.Id));
    }

    [Test]
    public async Task Writing_Should_DetachToTheRoot_When_ThePutCarriesANullParent()
    {
        var parent = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Engineering", null), HttpStatusCode.Created, Cancellation);
        var child = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", parent.Id), HttpStatusCode.Created, Cancellation);

        var moved = await Api.Teams(admin).UpdateAsync(child.Id, new TeamInput(null, "Platform", null), HttpStatusCode.OK, Cancellation);

        Assert.That(moved.ParentTeamId, Is.Null);
    }

    [Test]
    public async Task Writing_Should_FileAFieldErrorOnParent_When_ATeamIsItsOwnParent()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(admin).UpdateRawAsync(team.Id, new TeamInput(null, "Platform", team.Id), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "parentTeamId"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Writing_Should_RefuseTheCycle_When_ATeamMovesUnderItsGrandchild()
    {
        var top = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Engineering", null), HttpStatusCode.Created, Cancellation);
        var middle = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", top.Id), HttpStatusCode.Created, Cancellation);
        var bottom = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Payments", middle.Id), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(admin).UpdateRawAsync(top.Id, new TeamInput(null, "Engineering", bottom.Id), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "parentTeamId").FirstOrDefault(), Does.Contain("below this team"), response.Content);
    }

    [Test]
    public async Task Writing_Should_AnswerNotFound_When_TheTeamDoesNotExistHere()
    {
        var response = await Api.Teams(admin).UpdateRawAsync(Ids.NewId(), new TeamInput(null, "Platform", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Deleting_Should_RemoveTheTeam_When_ItIsEmpty()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(admin).DeleteRawAsync(team.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        Assert.That(await Access.TeamExistsAsync(north, team.Id, Cancellation), Is.False);
    }

    [Test]
    public async Task Deleting_Should_RemoveTheTeam_When_ItHasMembers()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);
        await Api.Teams(admin).PutMemberAsync(team.Id, memberId, new TeamMemberInput(false), HttpStatusCode.OK, Cancellation);

        var response = await Api.Teams(admin).DeleteRawAsync(team.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "membership confers nothing");
    }

    [Test]
    public async Task Deleting_Should_RefuseWithTheCount_When_TheTeamHoldsAGrant()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);
        await Seed.TeamProjectGrantAsync(north, RoleIds.Member, team.Id, atlas, Cancellation); // 034: was Viewer. A Member: a team takes no other project role.

        var response = await Api.Teams(admin).DeleteRawAsync(team.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "grants").FirstOrDefault(), Does.Contain("1 role grant"), response.Content);
    }

    [Test]
    public async Task Deleting_Should_LeaveTeamAndGrant_When_TheDeleteIsRefused()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);
        await Seed.TeamProjectGrantAsync(north, RoleIds.Member, team.Id, atlas, Cancellation); // 034: was Viewer. A Member: a team takes no other project role.

        var response = await Api.Teams(admin).DeleteRawAsync(team.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        var grants = await Access.TeamGrantCountAsync(north, team.Id, Cancellation);
        var exists = await Access.TeamExistsAsync(north, team.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(grants, Is.EqualTo(1), "the cascade would have revoked the grant silently");
            Assert.That(exists, Is.True);
        });
    }

    [Test]
    public async Task Deleting_Should_RefuseWithTheCount_When_TheTeamHasChildTeams()
    {
        var parent = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Engineering", null), HttpStatusCode.Created, Cancellation);
        await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", parent.Id), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(admin).DeleteRawAsync(parent.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "children").FirstOrDefault(), Does.Contain("1 team"), response.Content);
    }

    [Test]
    public async Task Deleting_Should_TakeTheMembershipsWithIt_When_ATeamIsDeleted()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);
        await Api.Teams(admin).PutMemberAsync(team.Id, memberId, new TeamMemberInput(false), HttpStatusCode.OK, Cancellation);

        var response = await Api.Teams(admin).DeleteRawAsync(team.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        Assert.That(await Access.TeamMembershipsAsync(north, team.Id, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Deleting_Should_Refuse_When_AManagerDeletes()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(lead).DeleteRawAsync(team.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Membership_Should_ReadBackOnTheTeam_When_AMemberOfThisCompanyJoins()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var staffed = await Api.Teams(admin).PutMemberAsync(team.Id, memberId, new TeamMemberInput(false), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(staffed.Members.Select(person => person.Id), Is.EqualTo(new[] { memberId }));
            Assert.That(staffed.Leads, Is.Empty);
        });
    }

    [Test]
    public async Task Membership_Should_ListTheLeadInBothLists_When_TheyJoinAsLead()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var staffed = await Api.Teams(admin).PutMemberAsync(team.Id, memberId, new TeamMemberInput(true), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(staffed.Leads, Has.Count.EqualTo(1));
            Assert.That(staffed.Members, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Membership_Should_RefuseAndWriteNoRow_When_TheAccountIsASiblingCompanys()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(admin).PutMemberRawAsync(team.Id, outsiderId, new TeamMemberInput(false), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await Access.TeamMembershipsAsync(north, team.Id, Cancellation), Is.Empty, "an invisible grant: a row the chart cannot place");
    }

    [Test]
    public async Task Membership_Should_RefuseAndWriteNoRow_When_TheMemberWasRemoved()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(admin).PutMemberRawAsync(team.Id, departedId, new TeamMemberInput(false), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await Access.TeamMembershipsAsync(north, team.Id, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Membership_Should_StaffThem_When_TheMemberIsStillInvited()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(admin).PutMemberRawAsync(team.Id, inviteeId, new TeamMemberInput(false), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "onboarding does not wait for acceptance");
    }

    [Test]
    public async Task Membership_Should_KeepOneRow_When_ThePutIsRepeated()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);
        await Api.Teams(admin).PutMemberAsync(team.Id, memberId, new TeamMemberInput(false), HttpStatusCode.OK, Cancellation);

        var response = await Api.Teams(admin).PutMemberRawAsync(team.Id, memberId, new TeamMemberInput(false), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await Access.TeamMembershipsAsync(north, team.Id, Cancellation), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Membership_Should_KeepJoinedAt_When_AMemberIsPromotedToLead()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);
        await Api.Teams(admin).PutMemberAsync(team.Id, memberId, new TeamMemberInput(false), HttpStatusCode.OK, Cancellation);
        var joined = (await Access.TeamMembershipsAsync(north, team.Id, Cancellation)).Single().JoinedAt;

        await Api.Teams(admin).PutMemberAsync(team.Id, memberId, new TeamMemberInput(true), HttpStatusCode.OK, Cancellation);

        var promoted = (await Access.TeamMembershipsAsync(north, team.Id, Cancellation)).Single();
        Assert.Multiple(() =>
        {
            Assert.That(promoted.IsLead, Is.True);
            Assert.That(promoted.JoinedAt, Is.EqualTo(joined), "a blind save resets the one fact the row carries");
        });
    }

    [Test]
    public async Task Membership_Should_RefuseAndKeepTheLead_When_TheBodyHasNoLeadFlag()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);
        await Api.Teams(admin).PutMemberAsync(team.Id, memberId, new TeamMemberInput(true), HttpStatusCode.OK, Cancellation);

        var response = await Api.Teams(admin).PutMemberRawAsync(team.Id, memberId, "{}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "{} must not read as lead=false and demote");
        Assert.That((await Access.TeamMembershipsAsync(north, team.Id, Cancellation)).Single().IsLead, Is.True);
    }

    [Test]
    public async Task Membership_Should_AnswerNoContent_When_TheRemovedPersonIsNotInTheTeam()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Teams(admin).RemoveMemberRawAsync(team.Id, memberId, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
    }

    [Test]
    public async Task Membership_Should_AnswerNotFound_When_TheTeamDoesNotExistHere()
    {
        var response = await Api.Teams(admin).PutMemberRawAsync(Ids.NewId(), memberId, new TeamMemberInput(false), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Membership_Should_Refuse_When_AManagerStaffsOrUnstaffs()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);

        var put = await Api.Teams(lead).PutMemberRawAsync(team.Id, memberId, new TeamMemberInput(false), Cancellation);
        var remove = await Api.Teams(lead).RemoveMemberRawAsync(team.Id, memberId, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), put.Content);
            Assert.That(remove.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), remove.Content);
        });
    }

    [Test]
    public async Task TeamGrantsReach_Should_ShowTheProjectOnTheNextRequest_When_AMemberJoinsAGrantedTeam()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);
        await Seed.TeamProjectGrantAsync(north, RoleIds.Member, team.Id, atlas, Cancellation); // 034: was Viewer. A Member: a team takes no other project role.
        var before = await Api.Projects(member).ListAsync(Cancellation);

        await Api.Teams(admin).PutMemberAsync(team.Id, memberId, new TeamMemberInput(false), HttpStatusCode.OK, Cancellation);

        var after = await Api.Projects(member).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Empty, "membership conveys zero project visibility");
            Assert.That(after.Select(project => project.Id), Is.EqualTo(new[] { atlas }));
        });
    }

    [Test]
    public async Task TeamGrantsReach_Should_TakeTheProjectAwayWithNoSignOut_When_TheMemberLeaves()
    {
        var team = await Api.Teams(admin).CreateAsync(new TeamInput(null, "Platform", null), HttpStatusCode.Created, Cancellation);
        await Seed.TeamProjectGrantAsync(north, RoleIds.Member, team.Id, atlas, Cancellation); // 034: was Viewer. A Member: a team takes no other project role.
        await Api.Teams(admin).PutMemberAsync(team.Id, memberId, new TeamMemberInput(false), HttpStatusCode.OK, Cancellation);

        var response = await Api.Teams(admin).RemoveMemberRawAsync(team.Id, memberId, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        Assert.That(await Api.Projects(member).ListAsync(Cancellation), Is.Empty, "the same session, read on the next request");
    }
}
