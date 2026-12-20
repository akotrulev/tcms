using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>What an invitation onto a project came to (plan 034).</summary>
internal abstract record ProjectInvite
{
    private ProjectInvite()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ProjectInvite;

    /// <summary>A fresh activation link was minted — 201.</summary>
    public sealed record Invited(ProjectInvitation View) : ProjectInvite;

    /// <summary>Already a member, or an unexpired invitation was outstanding — 200, nothing sent.</summary>
    public sealed record Unchanged(ProjectInvitation View) : ProjectInvite;
}
