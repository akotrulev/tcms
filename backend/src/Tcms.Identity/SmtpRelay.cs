using MailKit.Net.Smtp;
using MailKit.Security;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>
/// Opens a session on the <c>Tcms:Mail</c> relay: connect as <see cref="MailOptions.Security"/> says, then log in when a
/// username is set — and only over an encrypted connection, whatever the options say (<see cref="MailOptionsValidator"/> is the
/// first guard, this the second). The one place both senders (the invitation mailer and the email notification channel) connect, so they
/// cannot drift apart again.
/// </summary>
public static class SmtpRelay
{
    public static async Task OpenAsync(this SmtpClient client, MailOptions relay, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(relay);
        if (relay is not { IsConfigured: true, Host: { } host })
        {
            throw new InvalidOperationException("No SMTP relay is configured (Tcms:Mail:Host is unset).");
        }

        await RequestConnection.ReleaseAsync();
        await client.ConnectAsync(host, relay.Port, relay.Security, cancellationToken);
        if (relay is { HasCredentials: true, Username: { } username })
        {
            if (!client.IsSecure)
            {
                throw new AuthenticationException(
                    "The SMTP connection is not encrypted, so the relay's password is not sent. Set Tcms:Mail:Security to StartTls or SslOnConnect.");
            }

            await client.AuthenticateAsync(username, relay.Password ?? string.Empty, cancellationToken);
        }
    }
}
