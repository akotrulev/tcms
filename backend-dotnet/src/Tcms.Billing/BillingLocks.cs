using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Billing;

/// <summary>
/// Serialises the writers that read before they write (plan 032 D20). Without it two first budgets for one project both find none,
/// and the second breaks <c>uq_budget_project</c>.
/// </summary>
internal static class BillingLocks
{
    /// <summary>Held until the open transaction ends.</summary>
    public static Task LockUntilCommitAsync(this TcmsDbContext db, string key, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
}
