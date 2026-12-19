using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Staffing;

/// <summary>
/// Serialises the writers that read before they write (plan 032 D18). Without it two requests each see the state from before the
/// other: two bars for one person on one project, or two first profiles breaking <c>uq_person_profile</c>.
/// </summary>
internal static class StaffingLocks
{
    /// <summary>Held until the open transaction ends.</summary>
    public static Task LockUntilCommitAsync(this TcmsDbContext db, string key, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
}
