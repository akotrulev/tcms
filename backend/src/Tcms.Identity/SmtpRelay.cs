using MailKit.Net.Smtp;

namespace Tcms.Identity;

/// <summary>
/// Opens a session on the <c>Tcms:Mail</c> relay: connect as <see cref="MailOptions.Security"/> says, then log in when a
/// username is set. The one place both senders (the invitation mailer and the email notification channel) connect, so they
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

        await client.ConnectAsync(host, relay.Port, relay.Security, cancellationToken);
        if (relay is { HasCredentials: true, Username: { } username })
        {
            await client.AuthenticateAsync(username, relay.Password ?? string.Empty, cancellationToken);
        }
    }
}
