using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using SuiteEntity = Tcms.Repository.Persistence.Suite;

namespace Tcms.Repository.Cases;

/// <summary>A project's live suites by <c>key_seq</c>: the names a case shows, the list's tree bound, and the suite a detail's conditions come from.</summary>
internal static class LiveSuites
{
    public static async Task<IReadOnlyList<SuiteEntity>> OfProjectAsync(TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<SuiteEntity>().AsNoTracking()
            .Where(suite => suite.ProjectId == projectId && suite.DeletedAt == null)
            .OrderBy(suite => suite.KeySeq).ThenBy(suite => suite.Id)
            .ToListAsync(cancellationToken);
}
