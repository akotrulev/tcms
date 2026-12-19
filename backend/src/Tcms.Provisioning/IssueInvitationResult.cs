namespace Tcms.Provisioning;

/// <summary>What <c>issue-invitation</c> did: each outcome needs a different next step from the operator.</summary>
internal abstract record IssueInvitationResult
{
    private IssueInvitationResult()
    {
    }

    /// <summary>A fresh token was minted, and any previous one is dead.</summary>
    /// <param name="Link">The only time this value exists: a digest is stored, so nothing can reprint it.</param>
    public sealed record Issued(Guid CompanyId, Guid UserId, string DisplayName, string Link, DateTimeOffset ExpiresAt)
        : IssueInvitationResult;

    public sealed record NoSuchCompany : IssueInvitationResult;

    /// <summary>
    /// No account with the address, or one that is not a member here. One outcome on purpose: the next step is the same,
    /// and two would answer "does this address exist on the instance".
    /// </summary>
    public sealed record NotAMember : IssueInvitationResult;

    /// <summary>Nothing is issued for a live account: a link would be a supported way to take it over.</summary>
    public sealed record AlreadyActive : IssueInvitationResult;
}
