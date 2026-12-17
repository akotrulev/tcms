using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>POST /users</c> — putting a second person in the company, on an install with no mail relay: no oracle for who has
/// an account on the instance, a re-invite of an offboarded colleague that resets the membership, and a second click
/// that leaves the live invitation alone. Ported from
/// <c>backend/src/test/java/com/tcms/identity/UserInvitationEndpointTest.java</c>; its nested groups (Gate, Inviting,
/// Idempotence, Disclosure, Rejoining, Validation) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// <para>The Java replaced the mailer with a Mockito bean and read the activation link off it. Neither backend can be
/// handed a mock here: the Java in compose runs with no relay (<c>SMTP_HOST</c> empty, so its unconfigured mailer
/// answers <c>emailed: false</c>), and the shared .NET host is given none either, so both run the same install
/// (plan 026 D16). Everything the mock alone could show — <c>emailed: true</c>, nothing sent on a refusal or a rejected
/// payload, and the link redeemed (Rejoining's redemption and the Accepting group) — is
/// <see cref="UserInvitationDeliveryTests"/>, DotnetOnly against a real relay.</para>
/// <para>Each test has its own Acme (a Company Admin, a Test Lead on its project, an ordinary member, a settled member)
/// and Umbra; every invitee is minted by the test. As in the Java fixture, nobody holds the membership baseline.</para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class UserInvitationEndpointTests : BothBackendsTest
{
    private const string ForeignWording = "Preferred Wording Of Another Client";

    private Guid acme;
    private Guid umbra;
    private Guid settledId;
    private string settledEmail = string.Empty;
    private string admin = string.Empty;
    private string lead = string.Empty;
    private string member = string.Empty;

    [SetUp]
    public async Task SeedTheCompany()
    {
        acme = await Seed.CompanyAsync(Cancellation);
        umbra = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.NamedProjectAsync(acme, "IVA", "Invite Project", Cancellation);
        var adminId = await Seed.ActiveMemberAsync(acme, "iv-admin", "A. Admin (Acme)", Cancellation);
        var leadId = await Seed.ActiveMemberAsync(acme, "iv-lead", "L. Lead (Acme)", Cancellation);
        var memberId = await Seed.ActiveMemberAsync(acme, "iv-member", "M. Member (Acme)", Cancellation);
        settledEmail = NewAddress("iv-settled");
        settledId = await Seed.AccountAsync(settledEmail, "Sam Settled", null, Cancellation);
        await Seed.MembershipAsync(acme, settledId, "S. Settled (Acme)", MembershipState.Active, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, project, Cancellation);
        admin = await IssuedSessionAsync(adminId, acme);
        lead = await IssuedSessionAsync(leadId, acme);
        member = await IssuedSessionAsync(memberId, acme);
    }

    [Test]
    public async Task Gate_Should_Invite_When_ACompanyAdminAsks()
    {
        var response = await Api.Users(admin).InviteRawAsync(new UserInvitationInput("Nora Newcomer", NewAddress("iv-newcomer")), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
    }

    [Test]
    public async Task Gate_Should_Refuse_When_ATestLeadAsks()
    {
        var response = await Api.Users(lead).InviteRawAsync(new UserInvitationInput("Nora Newcomer", NewAddress("iv-newcomer")), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "project:members staffs a project, it does not admit people");
    }

    [Test]
    public async Task Gate_Should_Refuse_When_AnOrdinaryMemberAsks()
    {
        var response = await Api.Users(member).InviteRawAsync(new UserInvitationInput("Nora Newcomer", NewAddress("iv-newcomer")), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Gate_Should_WriteNoMembership_When_TheCallerIsRefused()
    {
        var address = NewAddress("iv-contractor");
        var elsewhere = await Seed.AccountAsync(address, ForeignWording, null, Cancellation);
        await Seed.MembershipAsync(umbra, elsewhere, ForeignWording, MembershipState.Active, Cancellation);

        var response = await Api.Users(lead).InviteRawAsync(new UserInvitationInput(ForeignWording, address), Cancellation);

        var membership = await Access.MembershipAsync(acme, elsewhere, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(membership, Is.Null, "a refused invite admitted somebody");
    }

    [Test]
    public async Task Gate_Should_AnswerUnauthorized_When_TheInviteIsAnonymous()
    {
        var response = await Api.Users(string.Empty).InviteRawAsync(new UserInvitationInput("Nora Newcomer", NewAddress("iv-newcomer")), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Inviting_Should_CreateThePersonAsInvitedWithAnExpiry_When_TheAddressIsNew()
    {
        var address = NewAddress("iv-newcomer");

        var invitation = await Api.Users(admin).InviteAsync(new UserInvitationInput("Nora Newcomer", address), HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(invitation.User.Status, Is.EqualTo(UserStatus.INVITED));
            Assert.That(invitation.User.Email, Is.EqualTo(address));
            Assert.That(invitation.Issued, Is.True);
            Assert.That(invitation.ExpiresAt, Is.Not.Null);
        });
    }

    [Test]
    public async Task Inviting_Should_StoreTheInvitersNameOnTheMembership_When_TheyTypeOne()
    {
        var invitation = await Api.Users(admin).InviteAsync(
            new UserInvitationInput("Nora Newcomer", NewAddress("iv-newcomer")), HttpStatusCode.Created, Cancellation);

        var membership = await Access.MembershipAsync(acme, invitation.User.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(invitation.User.DisplayName, Is.EqualTo("Nora Newcomer"));
            Assert.That(membership?.DisplayName, Is.EqualTo("Nora Newcomer"));
        });
    }

    [Test]
    public async Task Inviting_Should_ListThemAsInvited_When_TheDirectoryIsReadNext()
    {
        var invitation = await Api.Users(admin).InviteAsync(
            new UserInvitationInput("Nora Newcomer", NewAddress("iv-newcomer")), HttpStatusCode.Created, Cancellation);

        var directory = await Api.Users(admin).ListAsync(Cancellation);

        Assert.That(directory.SingleOrDefault(user => user.DisplayName == "Nora Newcomer")?.Status, Is.EqualTo(UserStatus.INVITED),
            $"the invitee {invitation.User.Id} is missing from GET /users");
    }

    [Test]
    public async Task Inviting_Should_GrantNothing_When_APersonIsInvited()
    {
        var invitation = await Api.Users(admin).InviteAsync(
            new UserInvitationInput("Nora Newcomer", NewAddress("iv-newcomer")), HttpStatusCode.Created, Cancellation);

        Assert.That(await Access.GrantIdsOfAsync(acme, invitation.User.Id, Cancellation), Is.Empty,
            "inviting and deciding what somebody may do are two acts with two gates");
    }

    [Test]
    public async Task Inviting_Should_ReportNotEmailedAndStillIssue_When_TheInstallHasNoRelay()
    {
        var invitation = await Api.Users(admin).InviteAsync(
            new UserInvitationInput("Nora Newcomer", NewAddress("iv-newcomer")), HttpStatusCode.Created, Cancellation);

        var outstanding = await Access.OutstandingInvitationIdsAsync(acme, invitation.User.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(invitation.Emailed, Is.False, "nobody should wait for a message nobody sent");
            Assert.That(invitation.Issued, Is.True, "issued and not emailed is what 'no relay here' looks like");
            Assert.That(invitation.ExpiresAt, Is.Not.Null);
            Assert.That(outstanding, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Idempotence_Should_AnswerOkAndMintNothing_When_TheSameAddressIsInvitedTwice()
    {
        var input = new UserInvitationInput("Nora Newcomer", NewAddress("iv-newcomer"));
        var first = await Api.Users(admin).InviteAsync(input, HttpStatusCode.Created, Cancellation);

        var second = await Api.Users(admin).InviteAsync(input, HttpStatusCode.OK, Cancellation);

        var outstanding = await Access.OutstandingInvitationIdsAsync(acme, first.User.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(second.Emailed, Is.False, "nothing was sent, so nothing is claimed");
            Assert.That(second.Issued, Is.False, "otherwise this reads as a mail outage on every second click");
            Assert.That(second.ExpiresAt, Is.EqualTo(first.ExpiresAt), "the invitation already in the invitee's inbox was replaced");
            Assert.That(outstanding, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Idempotence_Should_LeaveAnActiveMemberAlone_When_TheyAreInvitedUnderAnotherName()
    {
        var invitation = await Api.Users(admin).InviteAsync(
            new UserInvitationInput("Renamed By Mistake", settledEmail), HttpStatusCode.OK, Cancellation);

        var outstanding = await Access.OutstandingInvitationIdsAsync(acme, settledId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(invitation.ExpiresAt, Is.Null, "there is nothing to accept, so nothing expires");
            Assert.That(invitation.User.Status, Is.EqualTo(UserStatus.ACTIVE));
            Assert.That(invitation.User.DisplayName, Is.EqualTo("S. Settled (Acme)"), "a retried invite must not rename a colleague");
            Assert.That(invitation.Issued, Is.False);
            Assert.That(outstanding, Is.Empty);
        });
    }

    [Test]
    public async Task Idempotence_Should_MatchTheAddressCaseInsensitively_When_ARetryCapitalisesIt()
    {
        var address = NewAddress("iv-newcomer");
        var first = await Api.Users(admin).InviteAsync(new UserInvitationInput("Nora Newcomer", address), HttpStatusCode.Created, Cancellation);

        var second = await Api.Users(admin).InviteAsync(
            new UserInvitationInput("Nora Newcomer", address.ToUpperInvariant()), HttpStatusCode.OK, Cancellation);

        Assert.That(second.User.Id, Is.EqualTo(first.User.Id), "one person typed twice must not become two accounts");
    }

    [Test]
    public async Task Disclosure_Should_AnswerAsForABrandNewAddress_When_TheAddressHasAnAccountElsewhere()
    {
        var address = NewAddress("iv-contractor");
        var elsewhere = await Seed.AccountAsync(address, ForeignWording, null, Cancellation);
        await Seed.MembershipAsync(umbra, elsewhere, ForeignWording, MembershipState.Active, Cancellation);

        var existing = await Api.Users(admin).InviteAsync(new UserInvitationInput("The Contractor", address), HttpStatusCode.Created, Cancellation);
        var brandNew = await Api.Users(admin).InviteAsync(
            new UserInvitationInput("The Contractor", NewAddress("iv-newcomer")), HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(existing.User.Status, Is.EqualTo(brandNew.User.Status), "status");
            Assert.That(existing.User.DisplayName, Is.EqualTo(brandNew.User.DisplayName), "displayName");
            Assert.That(existing.User.LastLoginAt, Is.EqualTo(brandNew.User.LastLoginAt), "lastLoginAt");
            Assert.That(existing.User.Teams, Is.EqualTo(brandNew.User.Teams), "teams");
            Assert.That(existing.Emailed, Is.EqualTo(brandNew.Emailed), "emailed");
            Assert.That(existing.Issued, Is.EqualTo(brandNew.Issued), "issued");
        });
    }

    [Test]
    public async Task Disclosure_Should_ReuseTheAccount_When_TheAddressHasOneElsewhere()
    {
        var address = NewAddress("iv-contractor");
        var elsewhere = await Seed.AccountAsync(address, ForeignWording, null, Cancellation);
        await Seed.MembershipAsync(umbra, elsewhere, ForeignWording, MembershipState.Active, Cancellation);

        var invitation = await Api.Users(admin).InviteAsync(new UserInvitationInput("The Contractor", address), HttpStatusCode.Created, Cancellation);

        Assert.That(invitation.User.Id, Is.EqualTo(elsewhere), "refusing the address instead is the same oracle worn as a validation error");
    }

    [Test]
    public async Task Disclosure_Should_NeverShowTheOtherCompanysName_When_TheirAccountIsReused()
    {
        var address = NewAddress("iv-contractor");
        var elsewhere = await Seed.AccountAsync(address, ForeignWording, null, Cancellation);
        await Seed.MembershipAsync(umbra, elsewhere, ForeignWording, MembershipState.Active, Cancellation);

        var response = await Api.Users(admin).InviteRawAsync(new UserInvitationInput("The Contractor", address), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<UserInvitation>(response).User.DisplayName, Is.EqualTo("The Contractor"));
            Assert.That(response.Content, Does.Not.Contain(ForeignWording), "the other company's wording leaked into an Acme response");
        });
    }

    [Test]
    public async Task Disclosure_Should_LeaveTheOtherMembershipUntouched_When_TheirAccountIsReused()
    {
        var address = NewAddress("iv-contractor");
        var elsewhere = await Seed.AccountAsync(address, ForeignWording, null, Cancellation);
        await Seed.MembershipAsync(umbra, elsewhere, ForeignWording, MembershipState.Active, Cancellation);

        var response = await Api.Users(admin).InviteRawAsync(new UserInvitationInput("The Contractor", address), Cancellation);

        var theirs = await Access.MembershipAsync(umbra, elsewhere, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(theirs?.State, Is.EqualTo(MembershipState.Active));
            Assert.That(theirs?.DisplayName, Is.EqualTo(ForeignWording));
        });
    }

    [Test]
    public async Task Rejoining_Should_ReturnTheMembershipToInvited_When_AnOffboardedColleagueIsInvited()
    {
        var address = NewAddress("iv-departed");
        var departed = await Seed.AccountAsync(address, "Dee Departed", "an-existing-password", Cancellation);
        await Seed.MembershipAsync(acme, departed, "D. Departed (Acme)", MembershipState.Removed, Cancellation);

        var response = await Api.Users(admin).InviteRawAsync(new UserInvitationInput("Dee, Returning", address), Cancellation);

        var membership = await Access.MembershipAsync(acme, departed, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(membership?.State, Is.EqualTo(MembershipState.Invited), "left REMOVED, the link this sends is one redemption refuses");
        });
    }

    [Test]
    public async Task Rejoining_Should_Rename_When_TheReinviteTypesANewName()
    {
        var address = NewAddress("iv-departed");
        var departed = await Seed.AccountAsync(address, "Dee Departed", "an-existing-password", Cancellation);
        await Seed.MembershipAsync(acme, departed, "D. Departed (Acme)", MembershipState.Removed, Cancellation);

        var response = await Api.Users(admin).InviteRawAsync(new UserInvitationInput("Dee, Returning", address), Cancellation);

        var membership = await Access.MembershipAsync(acme, departed, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(membership?.DisplayName, Is.EqualTo("Dee, Returning"));
    }

    [TestCase("  ", "Nora", "email", TestName = "Validation_Should_RefuseOnEmail_When_TheEmailIsMissing")]
    [TestCase("Nora Newcomer", "Nora", "email", TestName = "Validation_Should_RefuseOnEmail_When_ItIsNotAnAddress")]
    [TestCase("iv-blank-name@example.test", "   ", "displayName", TestName = "Validation_Should_RefuseOnDisplayName_When_TheNameIsBlank")]
    public async Task Validation_Should_RefuseOnTheField_When_ItIsWrong(string email, string displayName, string field)
    {
        var response = await Api.Users(admin).InviteRawAsync(new UserInvitationInput(displayName, email), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Errors?.Keys, Does.Contain(field));
    }

    [Test]
    public async Task Validation_Should_ReportBothFields_When_BothAreWrong()
    {
        var response = await Api.Users(admin).InviteRawAsync(new UserInvitationInput(string.Empty, "nope"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Errors?.Keys, Is.SupersetOf(new[] { "email", "displayName" }),
            "the form is corrected once");
    }
}
