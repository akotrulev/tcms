using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Tcms.Identity.UnitTests;

/// <summary>
/// A relay that wants a login refuses the message; the invitation is already committed, so the refusal is a value
/// (<see cref="InvitationDelivery.Failed"/>), never an exception that fails the company's provisioning (the lab, 2026-12-20).
/// </summary>
[TestFixture]
public sealed class InvitationRelayRefusalTests
{
    private static readonly InvitationMessage Message = new(
        "new.comer@acme.test", "New Comer", "Acme Ltd", "http://localhost:5173/accept-invitation?token=s3cret",
        new DateTimeOffset(2026, 12, 24, 9, 5, 0, TimeSpan.Zero));

    [Test]
    public async Task Should_AnswerFailed_When_TheRelayDemandsStartTlsFirst()
    {
        using var relay = new TcpListener(IPAddress.Loopback, 0);
        relay.Start();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var refusing = RefuseMailFromAsync(relay, deadline.Token);
        var mailer = new SmtpInvitationMailer(
            Options.Create(new MailOptions { Host = "127.0.0.1", Port = ((IPEndPoint)relay.LocalEndpoint).Port }),
            Options.Create(new InvitationOptions()),
            NullLogger<SmtpInvitationMailer>.Instance);

        var delivery = await mailer.SendAsync(Message, deadline.Token);
        await refusing;

        Assert.That(delivery, Is.EqualTo(InvitationDelivery.Failed));
    }

    private static async Task RefuseMailFromAsync(TcpListener relay, CancellationToken cancellationToken)
    {
        using var client = await relay.AcceptTcpClientAsync(cancellationToken);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream);
        await using var writer = new StreamWriter(stream) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 relay");
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            var reply = line.StartsWith("MAIL", StringComparison.Ordinal)
                ? "530 5.7.0 Must issue a STARTTLS command first."
                : line == "QUIT" ? "221 bye" : "250 ok";
            await writer.WriteLineAsync(reply);
            if (line == "QUIT" || reply.StartsWith("530", StringComparison.Ordinal))
            {
                break;
            }
        }
    }
}
