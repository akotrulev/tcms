namespace Tcms.Identity;

/// <summary>Why an invitation was not redeemed — the Java <c>InvitationService.Rejection</c>, deliberately coarse.</summary>
public enum InvitationRefusal
{
    /// <summary>Unknown, expired, already redeemed, membership removed, or account deactivated: one answer.</summary>
    NotRedeemable,

    /// <summary>The chosen password failed the policy.</summary>
    PasswordUnacceptable,

    /// <summary>The account already has a password; this invitation only adds a membership.</summary>
    PasswordNotRequired,
}
