namespace Tcms.Identity.Persistence;

/// <summary>The values of <c>company_membership.status</c> — the Java <c>MembershipStatus</c>.</summary>
public static class MembershipStatus
{
    public const string Invited = "INVITED";

    /// <summary>The only status that opens the company gate of the permission evaluator.</summary>
    public const string Active = "ACTIVE";

    /// <summary>Offboarding is this status, never a deleted row.</summary>
    public const string Removed = "REMOVED";
}
