using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Work.Home;

/// <summary>A release as an item of Today names it.</summary>
internal sealed record TodayRelease(Guid ReleaseId, string StackName, string Version, DateOnly? TargetDate);

/// <summary>
/// What Today reads beyond needs-you, from <c>tracker</c>'s tables by SQL (plan 049 D6). RLS is the company predicate; the
/// release ids come from items the project gate has already passed.
/// </summary>
internal sealed class TodayFacts(TcmsDbContext db)
{
    /// <summary>The releases of <paramref name="releaseIds"/>, by id.</summary>
    public async Task<IReadOnlyDictionary<Guid, TodayRelease>> ReleasesAsync(
        IReadOnlyCollection<Guid> releaseIds, CancellationToken cancellationToken)
    {
        if (releaseIds.Count == 0)
        {
            return new Dictionary<Guid, TodayRelease>();
        }

        var ids = releaseIds.ToArray();
        var releases = await db.Database
            .SqlQuery<TodayRelease>($"""
                SELECT r.id AS "ReleaseId", s.name AS "StackName", r.version AS "Version", r.target_date AS "TargetDate"
                  FROM release r
                  JOIN stack s ON s.id = r.stack_id
                 WHERE r.id = ANY({ids})
                """)
            .ToListAsync(cancellationToken);
        return releases.ToDictionary(release => release.ReleaseId);
    }
}
