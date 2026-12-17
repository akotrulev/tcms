using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Identity;

/// <summary>
/// <c>Tcms.Identity</c>'s source and instruments (plan 026 §4, B5). The metric carries the bounded <c>outcome</c> only; the
/// span carries the company and user ids, never the address or the link.
/// </summary>
internal static class IdentityTelemetry
{
    /// <summary>One invitation mail, from the composed message to the relay's answer.</summary>
    public const string InvitationSendSpan = "identity.invitation.send";

    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Identity");

    public static readonly Counter<long> InvitationsSent = Module.Meter.CreateCounter<long>(
        "tcms.identity.invitation.sent", "{invitation}", "Invitation mails by outcome: sent, failed or unconfigured.");

    public static ActivitySource Source => Module.Source;

    public static string OutcomeOf(InvitationDelivery delivery) => delivery switch
    {
        InvitationDelivery.Sent => "sent",
        InvitationDelivery.Failed => "failed",
        InvitationDelivery.Unconfigured => "unconfigured",
        _ => throw new ArgumentOutOfRangeException(nameof(delivery), delivery, "Unknown invitation delivery."),
    };
}
