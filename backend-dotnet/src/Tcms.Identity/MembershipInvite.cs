using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>What an invite came to — the Java <c>MembershipInviteService.Invite</c>.</summary>
internal abstract record MembershipInvite
{
    private MembershipInvite()
    {
    }

    /// <summary>The caller does not hold <c>company:members</c> in this company.</summary>
    public sealed record Forbidden : MembershipInvite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : MembershipInvite;

    /// <summary>Already a member, or an unexpired invitation was outstanding — 200, nothing sent.</summary>
    public sealed record Unchanged(UserInvitation View) : MembershipInvite;

    /// <summary>A fresh activation link was minted — 201.</summary>
    public sealed record Invited(UserInvitation View) : MembershipInvite;
}
