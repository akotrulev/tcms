using Tcms.Identity;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// The invitation actually leaves the building: the link is in the message, the message is its only delivery channel,
/// nothing is sent for an issue that rolled back or issued nothing, and a dead relay does not undo the invitation it was
/// announcing. Ported from <c>backend/src/test/java/com/tcms/identity/InvitationMailTest.java</c>; drives
/// <see cref="IInvitationService"/> (B5) against a real relay, <see cref="MailFixture"/>.
/// </summary>
/// <remarks>
/// <para>DotnetOnly: the Java in compose mails its own configured relay, which the suite cannot repoint (plan 026 D16).
/// Two hosts of their own: one pointed at the relay, one at a relay that is down (<see cref="MailFixture.DeadRelaySettings"/>,
/// where the Java stopped its in-process GreenMail).</para>
/// <para>The Java provisioned a company to issue (<c>CompanyProvisioningService.provision</c>, Q7's subject); this seeds
/// what provisioning leaves before it issues and issues directly, as <see cref="InvitationServiceTests"/> does. The
/// relay is shared by the class's tests, so "nothing was sent" is the invitee's own mailbox holding no second message
/// rather than an emptied relay; the mail goes out before the call returns, so a mailbox is read once.</para>
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class InvitationMailTests : DotnetOnlyTest
{
    private MailFixture? mail;
    private TcmsAppFactory? relayed;
    private TcmsAppFactory? relayDown;

    private MailFixture Mail => mail ?? throw new InvalidOperationException("StartTheRelay has not run.");

    private InvitationFlow Invitations => new(relayed ?? throw new InvalidOperationException("StartTheRelay has not run."));

    private InvitationFlow InvitationsWithTheRelayDown =>
        new(relayDown ?? throw new InvalidOperationException("StartTheRelay has not run."));

    [OneTimeSetUp]
    public async Task StartTheRelay()
    {
        mail = await MailFixture.StartAsync(Cancellation);
        relayed = TcmsAppFactory.WithSettings(Postgres.AppConnectionStringPooled, Mail.HostSettings);
        relayDown = TcmsAppFactory.WithSettings(Postgres.AppConnectionStringPooled, MailFixture.DeadRelaySettings());
        relayed.Start();
        relayDown.Start();
    }

    [OneTimeTearDown]
    public async Task StopTheRelay()
    {
        if (relayed is not null)
        {
            await relayed.DisposeAsync();
        }

        if (relayDown is not null)
        {
            await relayDown.DisposeAsync();
        }

        if (mail is not null)
        {
            await mail.DisposeAsync();
        }
    }

    [Test]
    public async Task Should_CarryTheLinkToTheInviteeAndOnlyToThem_When_AnInvitationIsIssued()
    {
        var company = await Seed.NamedCompanyAsync("Mail Send Ltd", Cancellation);
        var admin = await Seed.UninvitedAdminAsync(company, "New Comer", Cancellation);

        var issued = await Invitations.IssueAsync(company, admin.UserId, Cancellation);

        var received = await Mail.ReceivedByAsync(admin.Email, Cancellation);
        Assert.That(received, Has.Count.EqualTo(1), $"mail to {admin.Email}");
        Assert.Multiple(() =>
        {
            Assert.That(received[0].To, Is.EqualTo(new[] { admin.Email }));
            Assert.That(received[0].Subject, Does.Contain("Mail Send Ltd"));
            Assert.That(received[0].Body, Does.Contain(issued.AcceptUrl), "the link is the whole purpose of the message");
            Assert.That(received[0].Body, Does.Contain("New Comer"));
            Assert.That(received[0].Body, Does.Contain("expires on"));
        });
    }

    [Test]
    public async Task Should_SendNothing_When_TheIssuingTransactionRollsBack()
    {
        var company = await Seed.NamedCompanyAsync("Mail Rollback Ltd", Cancellation);
        var admin = await Seed.UninvitedAdminAsync(company, "Rolled Back", Cancellation);
        await Invitations.IssueAsync(company, admin.UserId, Cancellation);
        await Seed.SpendInvitationAsync(company, admin.UserId, Cancellation);

        var issued = await Invitations.IssueAndRollBackAsync(company, admin.UserId, Cancellation);

        var received = await Mail.ReceivedByAsync(admin.Email, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(issued.Issued, Is.True, "the rolled-back call did mint, so sending is what is under test");
            Assert.That(received, Has.Count.EqualTo(1), "the link would name a row the rollback erased");
        });
    }

    [Test]
    public async Task Should_KeepTheInvitationValid_When_TheRelayIsDown()
    {
        var company = await Seed.NamedCompanyAsync("Mail Down Ltd", Cancellation);
        var admin = await Seed.UninvitedAdminAsync(company, "Relay Down", Cancellation);

        var issued = await InvitationsWithTheRelayDown.IssueAsync(company, admin.UserId, Cancellation);

        var accepted = await InvitationsWithTheRelayDown.AcceptAsync(InvitationFlow.SecretOf(issued), "correct-horse-battery", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(issued.AcceptUrl, Is.Not.Null, "valid whether or not anyone could be told about it");
            Assert.That(accepted, Is.InstanceOf<InvitationAcceptance.Accepted>(), "a mail outage must not take the invitation with it");
        });
    }

    [Test]
    public async Task Should_SendNothing_When_ASecondIssueMintsNothing()
    {
        var company = await Seed.NamedCompanyAsync("Mail Quiet Ltd", Cancellation);
        var admin = await Seed.UninvitedAdminAsync(company, "Quiet One", Cancellation);
        await Invitations.IssueAsync(company, admin.UserId, Cancellation);

        await Invitations.IssueAsync(company, admin.UserId, Cancellation);

        Assert.That(await Mail.ReceivedByAsync(admin.Email, Cancellation), Has.Count.EqualTo(1),
            "mailing the invitee on every top-up trains them to ignore the one that matters");
    }
}
