using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Identity;

/// <summary>
/// <c>Tcms.Identity</c>'s source and instruments (plan 026 §4, B5, B6). The metrics carry bounded values only (<c>outcome</c>, <c>surface</c>); the
/// spans carry the company, project and user ids, never the address or the link.
/// </summary>
internal static class IdentityTelemetry
{
    /// <summary>One invitation mail, from the composed message to the relay's answer.</summary>
    public const string InvitationSendSpan = "identity.invitation.send";

    /// <summary>One grant, change or revoke asked for by a person, from the gate to the committed row (plan 034).</summary>
    public const string RoleAssignmentWriteSpan = "identity.role_assignment.write";

    /// <summary>One invitation onto a project: the account, the membership, the Member grant and the link.</summary>
    public const string ProjectInviteSpan = "identity.project_invitation.create";

    /// <summary>One CI credential issued or revoked from its project.</summary>
    public const string CiCredentialWriteSpan = "identity.ci_credential.write";

    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Identity");

    public static readonly Counter<long> InvitationsSent = Module.Meter.CreateCounter<long>(
        "tcms.identity.invitation.sent", "{invitation}", "Invitation mails by outcome: sent, failed or unconfigured.");

    /// <summary>Writes to who holds what, by <c>method</c> and <c>outcome</c>, refusals included.</summary>
    public static readonly Counter<long> RoleAssignmentWrites = Module.Meter.CreateCounter<long>(
        "tcms.identity.role_assignment.writes", "{write}", "Role grant writes, by how they were asked for and how they ended.");

    public static readonly Counter<long> ProjectInvitations = Module.Meter.CreateCounter<long>(
        "tcms.identity.project_invitation.handled", "{invitation}", "Project invitations by outcome: invited, unchanged or invalid.");

    /// <summary>
    /// API tokens minted, by <c>surface</c>: <c>admin</c> (<c>/api-tokens</c>), <c>assistant</c> (<c>/me/assistants</c>),
    /// <c>project</c> (a project's CI credentials) or <c>server_agent</c> (a server agent's row, on revoke).
    /// </summary>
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
