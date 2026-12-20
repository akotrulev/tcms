namespace Tcms.Identity;

/// <summary>
/// The invitation and activation path, the only way into a company: a single-use secret, stored as a digest, that
/// admits its holder to one membership. The Java <c>InvitationService</c>.
/// </summary>
/// <remarks>
/// <see cref="IssueIfPendingAsync"/> runs in the caller's company scope and inside the caller's transaction when
/// there is one; the invitation mail goes out only after that transaction commits, before the call returns, and never
/// for a transaction that rolls back. With no transaction open the mail goes out at once. The preview and the
/// redemption run before authentication, find the invitation by digest alone and open its company themselves.
/// </remarks>
public interface IInvitationService
{
    /// <summary>
    /// Mints an invitation for <paramref name="userId"/>'s INVITED membership of <paramref name="companyId"/> unless an
    /// unexpired one is outstanding, which is left alone; a lapsed one is replaced. An ACTIVE or missing membership
    /// issues nothing.
    /// </summary>
    Task<InvitationIssue> IssueIfPendingAsync(Guid companyId, Guid userId, Guid? issuedBy, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces whatever invitation is outstanding with a new one, for a caller who needs the link itself: only a digest of a
    /// token is stored, so <see cref="IssueIfPendingAsync"/> can never hand back one already sent. An ACTIVE or missing
    /// membership issues nothing. It joins the caller's transaction, or runs in its own.
    /// </summary>
    Task<InvitationIssue> ReissueAsync(Guid companyId, Guid userId, Guid? issuedBy, CancellationToken cancellationToken);

    /// <summary>What a redeemable <paramref name="secret"/> admits its holder to; null for anything else.</summary>
    Task<InvitationDescription?> PreviewAsync(string? secret, CancellationToken cancellationToken);

    /// <summary>
    /// Redeems <paramref name="secret"/>: the membership becomes ACTIVE, and the account too when this is its first
    /// company, with <paramref name="password"/> (null when the account already has one).
    /// </summary>
    Task<InvitationAcceptance> AcceptAsync(string? secret, string? password, CancellationToken cancellationToken);
}
