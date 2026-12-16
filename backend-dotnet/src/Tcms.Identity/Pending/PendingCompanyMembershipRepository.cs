namespace Tcms.Identity.Pending;

/// <summary>Plan 026 Q1's stand-in for B2's membership repository.</summary>
internal sealed class PendingCompanyMembershipRepository : ICompanyMembershipRepository
{
    public Task<IReadOnlyList<Guid>> FindCompanyIdsForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");

    public Task<bool> IsActiveMemberAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");
}
