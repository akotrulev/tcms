using Microsoft.Extensions.Logging.Abstractions;

namespace Tcms.Identity.UnitTests;

/// <summary>The message is plain text carrying the one link; its outcome is a value, never an exception.</summary>
[TestFixture]
public sealed class InvitationMailTextTests
{
    private static readonly InvitationMessage Message = new(
        "new.comer@acme.test",
        "New Comer",
        "Acme Ltd",
        "http://localhost:5173/accept-invitation?token=s3cret",
        new DateTimeOffset(2026, 12, 24, 9, 5, 0, TimeSpan.Zero));

    [Test]
    public void Should_AddressTheInviteeFromTheConfiguredSender_When_TheMessageIsComposed()
    {
        using var mime = SmtpInvitationMailer.Compose(Message, "tcms@localhost");

        Assert.Multiple(() =>
        {
            Assert.That(mime.From.Mailboxes.Single().Address, Is.EqualTo("tcms@localhost"));
            Assert.That(mime.To.Mailboxes.Single().Address, Is.EqualTo("new.comer@acme.test"));
            Assert.That(mime.To.Mailboxes.Single().Name, Is.EqualTo("New Comer"));
            Assert.That(mime.Subject, Is.EqualTo("You have been invited to Acme Ltd"));
            Assert.That(mime.TextBody, Does.Contain("http://localhost:5173/accept-invitation?token=s3cret"));
            Assert.That(mime.HtmlBody, Is.Null, "a rewritten single-use link is spent before its owner clicks it");
        });
    }

    [Test]
    public void Should_StateTheExpiryInUtc_When_TheBodyIsWritten()
    {
        Assert.That(SmtpInvitationMailer.Body(Message), Does.Contain("expires on 24 December 2026 at 09:05 UTC"));
    }

    [Test]
    public void Should_KeepTheLinkAndAddressOutOfItsText_When_TheMessageIsLogged()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Message.ToString(), Does.Not.Contain("s3cret"));
            Assert.That(Message.ToString(), Does.Not.Contain("new.comer@acme.test"));
        });
    }

    [Test]
    public async Task Should_AnswerUnconfigured_When_NoRelayIsSet()
    {
        var mailer = new UnconfiguredInvitationMailer(NullLogger<UnconfiguredInvitationMailer>.Instance);

        Assert.That(await mailer.SendAsync(Message, CancellationToken.None), Is.EqualTo(InvitationDelivery.Unconfigured));
    }

    [TestCase("Sent", "sent")]
    [TestCase("Failed", "failed")]
    [TestCase("Unconfigured", "unconfigured")]
    public void Should_TagTheOutcome_When_AnInvitationSendIsCounted(string delivery, string outcome)
    {
        Assert.That(IdentityTelemetry.OutcomeOf(Enum.Parse<InvitationDelivery>(delivery)), Is.EqualTo(outcome));
    }

    [Test]
    public void Should_Refuse_When_TheOutcomeIsUnknown()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IdentityTelemetry.OutcomeOf((InvitationDelivery)99));
    }
}
