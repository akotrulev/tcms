using System.Globalization;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Tcms.Identity;

/// <summary>
/// Sends the invitation over SMTP through MailKit — the Java <c>SmtpInvitationMailer</c>, registered only when
/// <c>Tcms:Mail:Host</c> is set. Plain text on purpose: one sentence and one link, which survives the link rewriting some
/// gateways apply to HTML mail (a rewritten single-use token is spent before its owner clicks it).
/// </summary>
/// <remarks>
/// A refused or unreachable relay is logged as an error and answered <see cref="InvitationDelivery.Failed"/>, never thrown:
/// the invitation is already committed and redeemable. The log names the company, never the address or the link (plan 026
/// §4 keeps email out of every log message).
/// <para>The connection is secured and logged into as <see cref="MailOptions"/> says, through <see cref="SmtpRelay"/>.
/// ~~No TLS and no AUTH (plan 026 D37)~~ → superseded 2026-12-20: a relay that wants a login answers
/// <see cref="ServiceNotAuthenticatedException"/>, which escaped this catch and failed the company's provisioning on the lab.
/// It is now one more way the relay refuses.</para>
/// </remarks>
internal sealed partial class SmtpInvitationMailer(
    IOptions<MailOptions> mail, IOptions<InvitationOptions> invitation, ILogger<SmtpInvitationMailer> logger) : IInvitationMailer
{
    public async Task<InvitationDelivery> SendAsync(InvitationMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        using var mime = Compose(message, invitation.Value.FromAddress);
        using var client = new SmtpClient();
        try
        {
            await client.OpenAsync(mail.Value, cancellationToken);
            await client.SendAsync(mime, cancellationToken);
            await client.DisconnectAsync(quit: true, cancellationToken);
            Sent(message.CompanyName);
            return InvitationDelivery.Sent;
        }
        catch (Exception exception) when (exception is IOException or System.Net.Sockets.SocketException or CommandException
                                              or ProtocolException or SslHandshakeException or AuthenticationException
                                              or ServiceNotConnectedException or ServiceNotAuthenticatedException
                                              or TimeoutException)
        {
            NotSent(exception, message.CompanyName);
            return InvitationDelivery.Failed;
        }
    }

    internal static MimeMessage Compose(InvitationMessage message, string fromAddress) =>
        new(
            [MailboxAddress.Parse(fromAddress)],
            [new MailboxAddress(message.ToDisplayName, message.ToEmail)],
            $"You have been invited to {message.CompanyName}",
            new TextPart("plain") { Text = Body(message) });

    internal static string Body(InvitationMessage message) =>
        $"""
        Hello {message.ToDisplayName},

        You have been invited to {message.CompanyName}.

        Open the link below to choose a password and activate your account:

          {message.AcceptUrl}

        The link works once and expires on {message.ExpiresAt.UtcDateTime.ToString("d MMMM yyyy 'at' HH:mm 'UTC'", CultureInfo.InvariantCulture)}. If it has already expired, ask
        whoever invited you to issue a new one.

        If you were not expecting this invitation, you can ignore this message —
        nothing happens until the link is opened.

        """;

    [LoggerMessage(Level = LogLevel.Information, Message = "Invitation email sent for company '{CompanyName}'")]
    private partial void Sent(string companyName);

    [LoggerMessage(Level = LogLevel.Error, Message =
        "Could not send an invitation email for company '{CompanyName}'. The invitation IS issued and valid; issue a fresh "
        + "link and hand it over, or fix the relay.")]
    private partial void NotSent(Exception exception, string companyName);
}
