using Microsoft.EntityFrameworkCore;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

internal sealed class FederatedAccounts(TcmsDbContext db) : IFederatedAccounts
{
    public Task<UserIdentity?> FindLinkedAsync(Guid providerId, string subject, CancellationToken cancellationToken) =>
        db.Set<UserIdentity>().SingleOrDefaultAsync(
            identity => identity.ProviderId == providerId && identity.Subject == subject, cancellationToken);

    public async Task LinkAsync(UserIdentity identity, CancellationToken cancellationToken)
    {
        db.Set<UserIdentity>().Add(identity);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <remarks>
    /// The baseline is the third caller of the migration's function, and what it copies is the <em>call</em>: who gets the
    /// baseline is still stated once, in SQL. It runs after the membership is written, which is what makes it count.
    /// </remarks>
    public async Task ProvisionAsync(
        AppUser user, CompanyMembership membership, UserIdentity identity, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Set<AppUser>().Add(user);
        db.Set<CompanyMembership>().Add(membership);
        await db.SaveChangesAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"SELECT tcms_grant_company_read_baseline({membership.CompanyId})", cancellationToken);
        db.Set<UserIdentity>().Add(identity);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
