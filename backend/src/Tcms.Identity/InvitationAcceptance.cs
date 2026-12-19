namespace Tcms.Identity;

/// <summary>The result of redeeming — the Java <c>InvitationService.AcceptOutcome</c>.</summary>
public abstract record InvitationAcceptance
{
    private InvitationAcceptance()
    {
    }

    /// <summary>Redeemed. <see cref="PasswordSet"/> is false when the account already had one.</summary>
    public sealed record Accepted(Guid UserId, Guid CompanyId, string Email, bool PasswordSet) : InvitationAcceptance;

    /// <summary>Not redeemed; <see cref="Detail"/> is null when saying more would be an oracle.</summary>
    public sealed record Refused(InvitationRefusal Reason, string? Detail) : InvitationAcceptance;
}
