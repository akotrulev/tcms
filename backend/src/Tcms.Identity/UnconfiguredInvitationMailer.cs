using Microsoft.Extensions.Logging;

namespace Tcms.Identity;

/// <summary>
/// No relay: logs loudly and delivers nothing — the Java <c>MailConfiguration.UnconfiguredInvitationMailer</c>. WARN, because
/// an install in this state cannot onboard anyone by mail. The link is not logged: it is the credential, and a log is read
/// by more people, and kept longer, than the terminal an operator ran a command in.
/// </summary>
internal sealed partial class UnconfiguredInvitationMailer(ILogger<UnconfiguredInvitationMailer> logger) : IInvitationMailer
{
    public Task<InvitationDelivery> SendAsync(InvitationMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        NotEmailed(message.CompanyName);
        return Task.FromResult(InvitationDelivery.Unconfigured);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message =
        "No SMTP relay is configured (Tcms:Mail:Host is unset), so an invitation to '{CompanyName}' was NOT emailed. The "
        + "invitation is valid but UNDELIVERED: only a digest of its token is stored, so the link cannot be recovered from "
        + "the database. Issue a fresh one and hand it over, or configure a relay.")]
    private partial void NotEmailed(string companyName);
}
