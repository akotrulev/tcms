namespace Tcms.Identity;

/// <summary>What became of one invitation mail; the values are <c>tcms.identity.invitation.sent</c>'s <c>outcome</c>.</summary>
internal enum InvitationDelivery
{
    /// <summary>The relay accepted it.</summary>
    Sent,

    /// <summary>A relay is configured and refused or could not be reached: logged, and the invitation stays valid.</summary>
    Failed,

    /// <summary>No relay is configured: logged, nothing sent, and the invitation stays valid.</summary>
    Unconfigured,
}
