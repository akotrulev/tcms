using Tcms.Identity.Persistence;

namespace Tcms.Identity;

/// <summary>
/// The rows <see cref="FederatedIdentityService"/> reads and writes beyond the account and membership repositories: the
/// identity link, and the provisioning write with its <c>company:read</c> baseline.
/// </summary>
internal interface IFederatedAccounts
{
    Task<UserIdentity?> FindLinkedAsync(Guid providerId, string subject, CancellationToken cancellationToken);

    /// <summary>Stores a new link and every change tracked so far (the accounts' <c>last_login_at</c>).</summary>
    Task LinkAsync(UserIdentity identity, CancellationToken cancellationToken);

    /// <summary>
    /// Writes a just-in-time account in one transaction: the account, its ACTIVE membership, the company's
    /// <c>company:read</c> baseline (<c>tcms_grant_company_read_baseline</c>) and the identity.
    /// </summary>
    Task ProvisionAsync(AppUser user, CompanyMembership membership, UserIdentity identity, CancellationToken cancellationToken);

    /// <summary>Stores every change tracked so far.</summary>
    Task SaveAsync(CancellationToken cancellationToken);
}
