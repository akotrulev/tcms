namespace Tcms.Identity;

/// <summary>Company memberships — the Java <c>CompanyMembershipRepository</c>.</summary>
public interface ICompanyMembershipRepository
{
    /// <summary>
    /// The companies <paramref name="userId"/> holds an ACTIVE membership in — the one cross-company lookup, asked
    /// before any company is chosen. Leaves the caller's <c>app.current_company</c> as it found it.
    /// </summary>
    Task<IReadOnlyList<Guid>> FindCompanyIdsForUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Whether <paramref name="userId"/> is an ACTIVE member of <paramref name="companyId"/>.</summary>
    Task<bool> IsActiveMemberAsync(Guid companyId, Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Those of <paramref name="emails"/> that hold a membership of <paramref name="companyId"/>, in any status, matched
    /// without regard to case. An account that is no member here is not answered.
    /// </summary>
    Task<IReadOnlyList<MemberByEmail>> FindByEmailsAsync(
        Guid companyId, IReadOnlyList<string> emails, CancellationToken cancellationToken);
}
