using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>POST /users</c> on an install with a mail relay: the invitation goes out, nothing goes out for a refused caller or
/// a rejected payload, and the link that went out actually redeems. The half of
/// <c>backend/src/test/java/com/tcms/identity/UserInvitationEndpointTest.java</c> that needed its Mockito mailer —
/// <c>emailed: true</c>, <c>refusalIsInert</c>'s and <c>invalidRequestsAreInert</c>'s "sends nothing", Rejoining's
/// redemption, and the Accepting group; the rest is <see cref="UserInvitationEndpointTests"/>.
/// </summary>
/// <remarks>
/// DotnetOnly with its own host pointed at <see cref="MailFixture"/> (plan 026 D16): the Java in compose mails whatever
/// relay it was started with, which the suite cannot repoint. The relay is real, so where the Java captured the link off
/// its mock, this reads it from the invitee's mailbox, and "sent nothing" is the invitee's mailbox staying empty. Each
/// test has its own Acme and invitees; the mail goes out before the request answers, so a mailbox is read once.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class UserInvitationDeliveryTests : DotnetOnlyTest
{
    private const string Password = "a-long-enough-password";

    private MailFixture? mail;
    private TcmsAppFactory? host;
    private ApiClient? api;
    private Guid acme;
    private Guid umbra;
    private string admin = string.Empty;
    private string lead = string.Empty;

    private MailFixture Mail => mail ?? throw new InvalidOperationException("StartTheRelay has not run.");

    private TcmsAppFactory Host => host ?? throw new InvalidOperationException("StartTheRelay has not run.");

    private ApiClient Api => api ?? throw new InvalidOperationException("SeedTheCompany has not run.");

    private IdentityProbe Identity => new(Postgres.OwnerConnectionString);

    private AccessProbe Access => new(Postgres.OwnerConnectionString);

    [OneTimeSetUp]
    public async Task StartTheRelay()
    {
        mail = await MailFixture.StartAsync(Cancellation);
        host = TcmsAppFactory.WithSettings(Postgres.AppConnectionStringPooled, Mail.HostSettings);
        host.Start();
    }

    [OneTimeTearDown]
    public async Task StopTheRelay()
    {
        if (host is not null)
        {
            await host.DisposeAsync();
        }

        if (mail is not null)
        {
            await mail.DisposeAsync();
        }
    }

    [SetUp]
    public async Task SeedTheCompany()
    {
        api = ApiClient.ForHost(Host);
        acme = await Seed.NamedCompanyAsync("Acme", Cancellation);
        umbra = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.NamedProjectAsync(acme, "IVA", "Invite Project", Cancellation);
        var adminId = await Seed.ActiveMemberAsync(acme, "iv-admin", "A. Admin (Acme)", Cancellation);
        var leadId = await Seed.ActiveMemberAsync(acme, "iv-lead", "L. Lead (Acme)", Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, project, Cancellation);
        admin = Host.SessionFor(adminId, acme, await Identity.PermissionVersionAsync(adminId, Cancellation), Ids.NewId());
        lead = Host.SessionFor(leadId, acme, await Identity.PermissionVersionAsync(leadId, Cancellation), Ids.NewId());
    }

    [TearDown]
    public void CloseTheClient()
    {
        api?.Dispose();
    }

    [Test]
    public async Task Should_EmailTheLinkToTheInviteeAndSaySo_When_ARelayIsConfigured()
    {
        var address = $"newcomer-{Ids.NewId():N}@iv-acme.test";

        var invitation = await Api.Users(admin).InviteAsync(new UserInvitationInput("Nora Newcomer", address), HttpStatusCode.Created, Cancellation);

        var received = await Mail.ReceivedByAsync(address, Cancellation);
        Assert.That(received, Has.Count.EqualTo(1), $"mail to {address}");
        Assert.Multiple(() =>
        {
            Assert.That(invitation.Emailed, Is.True);
            Assert.That(received[0].To, Is.EqualTo(new[] { address }));
            Assert.That(received[0].Body, Does.Contain($"{TcmsAppFactory.InvitationBaseUrl}/accept-invitation?token="));
        });
    }

    [Test]
    public async Task Should_SendNothing_When_TheCallerIsRefused()
    {
        var address = $"contractor-{Ids.NewId():N}@iv-elsewhere.test";
        var elsewhere = await Seed.AccountAsync(address, "Preferred Wording Of Another Client", null, Cancellation);
        await Seed.MembershipAsync(umbra, elsewhere, "Preferred Wording Of Another Client", MembershipState.Active, Cancellation);

        var response = await Api.Users(lead).InviteRawAsync(new UserInvitationInput("The Contractor", address), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await Mail.ReceivedByAsync(address, Cancellation), Is.Empty,
            "a refused caller must not learn from a mail whether the address is known here");
    }

    [Test]
    public async Task Should_SendNothing_When_ThePayloadIsRejected()
    {
        var address = $"newcomer-{Ids.NewId():N}@iv-acme.test";

        var response = await Api.Users(admin).InviteRawAsync(new UserInvitationInput("   ", address), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(await Mail.ReceivedByAsync(address, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Rejoining_Should_RedeemTheLinkAndActivate_When_AnOffboardedColleagueIsReinvited()
    {
        var address = $"departed-{Ids.NewId():N}@iv-acme.test";
        var departed = await Seed.AccountAsync(address, "Dee Departed", "an-existing-password", Cancellation);
        await Seed.MembershipAsync(acme, departed, "D. Departed (Acme)", MembershipState.Removed, Cancellation);
        await Api.Users(admin).InviteAsync(new UserInvitationInput("Dee, Returning", address), HttpStatusCode.Created, Cancellation);
        var token = await Mail.InvitationTokenSentToAsync(address, Cancellation);

        var accepted = await Api.Auth.AcceptInvitationRawAsync(token, new InvitationAcceptDto(), Cancellation);

        var membership = await Access.MembershipAsync(acme, departed, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), $"the invitation this sent was not redeemable: {accepted.Content}");
            Assert.That(membership?.State, Is.EqualTo(MembershipState.Active));
        });
    }

    [Test]
    public async Task Accepting_Should_LetTheInviteeReadTheDirectory_When_TheyAccept()
    {
        var address = $"newcomer-{Ids.NewId():N}@iv-acme.test";
        var invitation = await Api.Users(admin).InviteAsync(new UserInvitationInput("Nora Newcomer", address), HttpStatusCode.Created, Cancellation);
        var token = await Mail.InvitationTokenSentToAsync(address, Cancellation);

        var accepted = await Api.Auth.AcceptInvitationRawAsync(token, new InvitationAcceptDto { Password = Password }, Cancellation);

        Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), accepted.Content);
        var session = Host.SessionFor(invitation.User.Id, acme, await Identity.PermissionVersionAsync(invitation.User.Id, Cancellation), Ids.NewId());
        Assert.That(await Api.Users(session).ListAsync(Cancellation), Is.Not.Empty,
            "an accepted member holds company:read: acceptance grants the baseline");
    }

    [Test]
    public async Task Accepting_Should_StillSeeNoProjects_When_NobodyGrantedOne()
    {
        var address = $"newcomer-{Ids.NewId():N}@iv-acme.test";
        var invitation = await Api.Users(admin).InviteAsync(new UserInvitationInput("Nora Newcomer", address), HttpStatusCode.Created, Cancellation);
        var token = await Mail.InvitationTokenSentToAsync(address, Cancellation);

        var accepted = await Api.Auth.AcceptInvitationRawAsync(token, new InvitationAcceptDto { Password = Password }, Cancellation);

        Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), accepted.Content);
        var session = Host.SessionFor(invitation.User.Id, acme, await Identity.PermissionVersionAsync(invitation.User.Id, Cancellation), Ids.NewId());
        Assert.That(await Api.Projects(session).ListAsync(Cancellation), Is.Empty, "membership conveys zero project visibility");
    }
}
