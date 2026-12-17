using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Identity;

/// <summary>
/// <c>Tcms.Identity</c>'s source and instruments (plan 026 §4, B5, B6). The metrics carry bounded values only (<c>outcome</c>, <c>surface</c>); the
/// span carries the company and user ids, never the address or the link.
/// </summary>
internal static class IdentityTelemetry
{
    /// <summary>One invitation mail, from the composed message to the relay's answer.</summary>
    public const string InvitationSendSpan = "identity.invitation.send";

    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Identity");

    public static readonly Counter<long> InvitationsSent = Module.Meter.CreateCounter<long>(
        "tcms.identity.invitation.sent", "{invitation}", "Invitation mails by outcome: sent, failed or unconfigured.");

    /// <summary>API tokens minted, by <c>surface</c>: <c>admin</c> (<c>/api-tokens</c>) or <c>assistant</c> (<c>/me/assistants</c>).</summary>
    public static readonly Counter<long> ApiTokensIssued = Module.Meter.CreateCounter<long>(
        "tcms.identity.api_token.issued", "{token}", "API tokens issued, by the surface that issued them.");

    /// <summary>API tokens revoked, by <c>surface</c>; a repeat revoke of an already-revoked token is not counted.</summary>
    public static readonly Counter<long> ApiTokensRevoked = Module.Meter.CreateCounter<long>(
        "tcms.identity.api_token.revoked", "{token}", "API tokens revoked, by the surface that revoked them.");

    public static ActivitySource Source => Module.Source;

    public static string OutcomeOf(InvitationDelivery delivery) => delivery switch
    {
        InvitationDelivery.Sent => "sent",
        InvitationDelivery.Failed => "failed",
        InvitationDelivery.Unconfigured => "unconfigured",
        _ => throw new ArgumentOutOfRangeException(nameof(delivery), delivery, "Unknown invitation delivery."),
    };
}
