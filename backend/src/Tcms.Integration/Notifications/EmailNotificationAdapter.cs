using System.Net;
using System.Text;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Tcms.Http.Contract;
using Tcms.Identity;

namespace Tcms.Integration.Notifications;

/// <summary>
/// An email channel over the invitations' relay, <c>Tcms:Mail</c> (plan 026 §5), as text and HTML. An install with no relay fails
/// here, at delivery, where the history can say so, and not at start. No TLS and no AUTH, as the invitation mail (plan 026 D37).
/// The whole exchange has the webhook's ten seconds: MailKit's <c>Timeout</c> does not bound an asynchronous read.
/// </summary>
internal sealed class EmailNotificationAdapter(
    IOptions<MailOptions> relay, IOptions<NotificationMailOptions> mail, TimeProvider time) : INotificationChannelPort
{
    public NotificationChannelKind Kind => NotificationChannelKind.EMAIL;

    public async Task DeliverAsync(RenderedNotification notification, ChannelConfig config, CancellationToken cancellationToken)
    {
        if (relay.Value is not { IsConfigured: true, Host: { } host })
        {
            throw new InvalidOperationException(
                "No SMTP relay is configured (Tcms:Mail:Host is unset), so this email channel cannot deliver. Configure a relay or "
                + "disable the channel.");
        }

        using var message = Compose(notification, config.Recipients, mail.Value.FromAddress);
        using var client = new SmtpClient();
        using var elapsed = new CancellationTokenSource(OutboundHttp.ResponseTimeout, time);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, elapsed.Token);
        await client.ConnectAsync(host, relay.Value.Port, SecureSocketOptions.None, deadline.Token);
        await client.SendAsync(message, deadline.Token);
        await client.DisconnectAsync(quit: true, deadline.Token);
    }

    internal static MimeMessage Compose(RenderedNotification notification, IReadOnlyList<string> recipients, string fromAddress)
    {
        var body = new BodyBuilder { TextBody = notification.AsPlainText(), HtmlBody = Html(notification) };
        return new MimeMessage(
            [MailboxAddress.Parse(fromAddress)],
            recipients.Select(MailboxAddress.Parse).ToList(),
            notification.Title,
            body.ToMessageBody());
    }

    private static string Html(RenderedNotification notification)
    {
        var body = new StringBuilder("<h2>").Append(Escape(notification.Title))
            .Append("</h2><p>").Append(Escape(notification.Summary)).Append("</p>");
        if (notification.Facts.Count > 0)
        {
            body.Append("<ul>");
            foreach (var fact in notification.Facts)
            {
                body.Append("<li><strong>").Append(Escape(fact.Label)).Append("</strong>: ").Append(Escape(fact.Value)).Append("</li>");
            }

            body.Append("</ul>");
        }

        return body.ToString();
    }

    private static string Escape(string text) => WebUtility.HtmlEncode(text);
}
