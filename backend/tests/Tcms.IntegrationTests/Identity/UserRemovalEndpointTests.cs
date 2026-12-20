using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>DELETE /users/{userId}</c> — offboarding a colleague: the session revoked rather than left to expire, a pending
/// invitation cancelled, grants made inert rather than deleted, and no administrator able to remove themselves. Ported
/// from <c>backend/src/test/java/com/tcms/identity/UserRemovalEndpointTest.java</c>; its nested groups (Gate, Removing,
/// Revocation, Pending, SelfRemoval) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// Each test has its own Acme (two Company Admins, a Manager on its project, an ordinary member) and Umbra; whoever is
/// removed is minted by the test: a joiner seeded ACTIVE as <c>J. Joiner (Acme)</c>, or an invitee invited through
/// <c>POST /users</c> so the invitation row is the product's own. As in the Java fixture, nobody holds the membership
/// baseline. Sessions are signed at the account's current <c>pv</c>, as the Java's <c>tokenFor</c> did.
/// </remarks>
[TestFixture]
public sealed class UserRemovalEndpointTests : ApiTest
{
    private const string RemovedAction = "company_membership.removed";
    private const string JoinerName = "J. Joiner (Acme)";

    private Guid acme;
    private Guid umbra;
    private Guid project;
    private Guid adminId;
    private Guid deputyId;
    private Guid memberId;
    private string admin = string.Empty;
    private string lead = string.Empty;
    private string member = string.Empty;

    [SetUp]
    public async Task SeedTheCompany()
    {
        acme = await Seed.CompanyAsync(Cancellation);
        umbra = await Seed.CompanyAsync(Cancellation);
        project = await Seed.NamedProjectAsync(acme, "RMA", "Removal Project", Cancellation);
        adminId = await Seed.ActiveMemberAsync(acme, "rm-admin", "A. Admin (Acme)", Cancellation);
        deputyId = await Seed.ActiveMemberAsync(acme, "rm-deputy", "D. Deputy (Acme)", Cancellation);
        var leadId = await Seed.ActiveMemberAsync(acme, "rm-lead", "L. Lead (Acme)", Cancellation);
        memberId = await Seed.ActiveMemberAsync(acme, "rm-member", "M. Member (Acme)", Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, deputyId, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Manager, leadId, project, Cancellation);
        admin = await IssuedSessionAsync(adminId, acme);
        lead = await IssuedSessionAsync(leadId, acme);
        member = await IssuedSessionAsync(memberId, acme);
    }

    [Test]
    public async Task Gate_Should_RemoveTheMember_When_ACompanyAdminAsks()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);

        var response = await Api.Users(admin).RemoveRawAsync(joiner, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
    }

    [Test]
    public async Task Gate_Should_Refuse_When_AManagerAsks()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);

        var response = await Api.Users(lead).RemoveRawAsync(joiner, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "project:members staffs a project, it does not offboard");
    }

    [Test]
    public async Task Gate_Should_Refuse_When_AnOrdinaryMemberAsks()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);

        var response = await Api.Users(member).RemoveRawAsync(joiner, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Gate_Should_ChangeNeitherMembershipNorSession_When_TheCallerIsRefused()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);
        var before = await Identity.PermissionVersionAsync(joiner, Cancellation);

        var response = await Api.Users(lead).RemoveRawAsync(joiner, Cancellation);

        var membership = await Access.MembershipAsync(acme, joiner, Cancellation);
        var after = await Identity.PermissionVersionAsync(joiner, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(membership?.State, Is.EqualTo(MembershipState.Active));
            Assert.That(after, Is.EqualTo(before), "a refused removal signed somebody out");
        });
    }

    [Test]
    public async Task Gate_Should_AnswerUnauthorized_When_TheRemovalIsAnonymous()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);

        var response = await Api.Users(string.Empty).RemoveRawAsync(joiner, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Removing_Should_TakeThemOutOfTheDirectory_When_AnActiveMemberIsRemoved()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);

        var response = await Api.Users(admin).RemoveRawAsync(joiner, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var membership = await Access.MembershipAsync(acme, joiner, Cancellation);
        var directory = await Api.Users(admin).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(membership?.State, Is.EqualTo(MembershipState.Removed));
            Assert.That(directory.Select(user => user.Id), Does.Not.Contain(joiner));
        });
    }

    [Test]
    public async Task Removing_Should_LeaveTheAccountActive_When_OneCompanyOffboardsThem()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);

        var response = await Api.Users(admin).RemoveRawAsync(joiner, Cancellation);

        var account = await Access.AccountAsync(joiner, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        Assert.That(account.Status, Is.EqualTo("ACTIVE"), "app_user is instance-level; one company's admin does not offboard the instance");
    }

    [Test]
    public async Task Removing_Should_KeepTheGrantsButMakeThemInert_When_AMemberIsRemoved()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Member, joiner, project, Cancellation); // 034: was Viewer. A Member: the role is incidental, the grant is what removal keeps or drops.
        var heldBefore = await Api.Me(await IssuedSessionAsync(joiner, acme)).PermissionKeysAsync(project, Cancellation);

        await Api.Users(admin).RemoveRawAsync(joiner, Cancellation);

        var grants = await Access.GrantIdsOfAsync(acme, joiner, Cancellation);
        var heldAfter = await Api.Me(await IssuedSessionAsync(joiner, acme)).PermissionKeysAsync(project, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(heldBefore, Is.Not.Empty, "the fixture's grant conveys nothing, so the assertion below proves nothing");
            Assert.That(grants, Is.Not.Empty, "offboarding deleted grants instead of making them inert");
            Assert.That(heldAfter, Is.Empty, "a removed member still holds permissions in this company");
        });
    }

    [Test]
    public async Task Removing_Should_AnswerNoContentAndAuditOnce_When_TheMemberIsAlreadyRemoved()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);
        await Api.Users(admin).RemoveRawAsync(joiner, Cancellation);

        var again = await Api.Users(admin).RemoveRawAsync(joiner, Cancellation);

        var audits = await Access.AuditRowsAsync(acme, RemovedAction, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), again.Content);
            Assert.That(audits.Where(row => row.TargetIds.Contains(joiner)).ToList(), Has.Count.EqualTo(1),
                "a repeated click buried the removal that mattered under one that did nothing");
        });
    }

    [Test]
    public async Task Removing_Should_AnswerNoContentAndTouchNothing_When_TheIdNamesAnotherCompanysMember()
    {
        var elsewhere = await Seed.ActiveMemberAsync(umbra, "rm-contractor", "C. Contractor (Umbra)", Cancellation);

        var response = await Api.Users(admin).RemoveRawAsync(elsewhere, Cancellation);

        var membership = await Access.MembershipAsync(umbra, elsewhere, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "a non-member and an invisible member are one answer");
            Assert.That(membership?.State, Is.EqualTo(MembershipState.Active));
        });
    }

    [Test]
    public async Task Removing_Should_AuditOnceWithWhoLeft_When_AnActiveMemberIsRemoved()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);

        var response = await Api.Users(admin).RemoveRawAsync(joiner, Cancellation);

        var audits = (await Access.AuditRowsAsync(acme, RemovedAction, Cancellation)).Where(row => row.TargetIds.Contains(joiner)).ToList();
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        Assert.That(audits, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(audits[0].ActorUserId, Is.EqualTo(adminId));
            Assert.That(audits[0].TargetIds, Is.EqualTo(new[] { joiner }));
            Assert.That(audits[0].ProjectId, Is.Null, "a departure belongs to the company, not to one engagement");
            Assert.That(audits[0].Changes["displayName"], Is.EqualTo(JoinerName), "the directory no longer shows it");
            Assert.That(audits[0].Changes["wasPending"], Is.EqualTo("false"));
            Assert.That(audits[0].Changes["invitationCancelled"], Is.EqualTo("false"));
        });
    }

    [Test]
    public async Task Revocation_Should_RefuseTheirExistingSession_When_TheNextRequestArrives()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);
        var theirs = await IssuedSessionAsync(joiner, acme);
        var before = await Api.Me(theirs).PermissionsRawAsync(null, Cancellation);

        await Api.Users(admin).RemoveRawAsync(joiner, Cancellation);

        var after = await Api.Me(theirs).PermissionsRawAsync(null, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the fixture's session does not work, so the next line proves nothing");
            Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "the session outlived the removal");
        });
    }

    [Test]
    public async Task Revocation_Should_MoveTheEpochExactlyOnce_When_TheRemovalIsRepeated()
    {
        var joiner = await Seed.ActiveMemberAsync(acme, "rm-joiner", JoinerName, Cancellation);
        var before = await Identity.PermissionVersionAsync(joiner, Cancellation);

        var first = await Api.Users(admin).RemoveRawAsync(joiner, Cancellation);
        var afterFirst = await Identity.PermissionVersionAsync(joiner, Cancellation);
        await Api.Users(admin).RemoveRawAsync(joiner, Cancellation);

        var afterSecond = await Identity.PermissionVersionAsync(joiner, Cancellation);
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), first.Content);
        Assert.Multiple(() =>
        {
            Assert.That(afterFirst, Is.EqualTo(before + 1));
            Assert.That(afterSecond, Is.EqualTo(afterFirst), "a repeat signed them out again");
        });
    }

    [Test]
    public async Task Pending_Should_CancelTheOutstandingInvitation_When_AnInviteeIsRemoved()
    {
        var invitee = await Api.Users(admin).InviteAsync(
            new UserInvitationInput(JoinerName, NewAddress("rm-invitee")), HttpStatusCode.Created, Cancellation);
        var before = await Access.OutstandingInvitationIdsAsync(acme, invitee.User.Id, Cancellation);

        await Api.Users(admin).RemoveRawAsync(invitee.User.Id, Cancellation);

        var after = await Access.OutstandingInvitationIdsAsync(acme, invitee.User.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Not.Empty, "the invite wrote no invitation, so the next line proves nothing");
            Assert.That(after, Is.Empty, "a live activation link survived the offboarding");
        });
    }

    [Test]
    public async Task Pending_Should_MintANewInvitation_When_ARemovedInviteeIsInvitedAgain()
    {
        var address = NewAddress("rm-invitee");
        var invitee = await Api.Users(admin).InviteAsync(new UserInvitationInput(JoinerName, address), HttpStatusCode.Created, Cancellation);
        var first = await Access.OutstandingInvitationIdsAsync(acme, invitee.User.Id, Cancellation);
        await Api.Users(admin).RemoveRawAsync(invitee.User.Id, Cancellation);

        var again = await Api.Users(admin).InviteRawAsync(new UserInvitationInput(JoinerName, address), Cancellation);

        var outstanding = await Access.OutstandingInvitationIdsAsync(acme, invitee.User.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"200 revives the link issued before the offboarding: {again.Content}");
            Assert.That(outstanding, Has.Count.EqualTo(1));
            Assert.That(outstanding, Is.Not.EquivalentTo(first));
        });
    }

    [Test]
    public async Task Pending_Should_RecordTheCancellation_When_AnInviteeIsRemoved()
    {
        var invitee = await Api.Users(admin).InviteAsync(
            new UserInvitationInput(JoinerName, NewAddress("rm-invitee")), HttpStatusCode.Created, Cancellation);

        await Api.Users(admin).RemoveRawAsync(invitee.User.Id, Cancellation);

        var audit = (await Access.AuditRowsAsync(acme, RemovedAction, Cancellation)).First(row => row.TargetIds.Contains(invitee.User.Id));
        Assert.Multiple(() =>
        {
            Assert.That(audit.Changes["wasPending"], Is.EqualTo("true"), "withdrawing an invitation is not offboarding a colleague");
            Assert.That(audit.Changes["invitationCancelled"], Is.EqualTo("true"));
        });
    }

    [Test]
    public async Task SelfRemoval_Should_RefuseOnUserId_When_AnAdministratorRemovesThemselves()
    {
        var response = await Api.Users(admin).RemoveRawAsync(adminId, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        var membership = await Access.MembershipAsync(acme, adminId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Errors?.Keys, Does.Contain("userId"), "the refusal must land on the control that caused it");
            Assert.That(membership?.State, Is.EqualTo(MembershipState.Active));
        });
    }

    [Test]
    public async Task SelfRemoval_Should_KeepTheLastAdministrator_When_TheOtherOneWasRemoved()
    {
        var deputyRemoved = await Api.Users(admin).RemoveRawAsync(deputyId, Cancellation);
        var selfRemoved = await Api.Users(admin).RemoveRawAsync(adminId, Cancellation);

        var membership = await Access.MembershipAsync(acme, adminId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(deputyRemoved.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deputyRemoved.Content);
            Assert.That(selfRemoved.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), selfRemoved.Content);
            Assert.That(membership?.State, Is.EqualTo(MembershipState.Active));
        });
    }

    [Test]
    public async Task SelfRemoval_Should_RefuseBeforeLookingAtTheTarget_When_AnOrdinaryMemberNamesThemselves()
    {
        var response = await Api.Users(member).RemoveRawAsync(memberId, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "a 400 would answer a caller with no right to ask");
    }
}
