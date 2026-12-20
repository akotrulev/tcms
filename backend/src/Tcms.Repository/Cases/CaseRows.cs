using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Cases;

/// <summary>The two case reads every write needs, tracked: a write mutates the very row it read.</summary>
internal static class CaseRows
{
    /// <summary>The case, when it is live and in this project. The project predicate is what stops a two-segment path writing another project's case.</summary>
    public static Task<TestCaseRow?> TrackedLiveInProjectAsync(TcmsDbContext db, Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        db.Set<TestCaseRow>().FirstOrDefaultAsync(
            row => row.Id == caseId && row.ProjectId == projectId && row.DeletedAt == null, cancellationToken);

    /// <summary>
    /// The automation key, when another case of this company already reports under it — a soft-deleted one included, because the unique
    /// index does not exclude retired rows and a checked message is better than the 500 a violation would be. Empty when it is free.
    /// </summary>
    public static async Task<IReadOnlySet<string>> TakenAmongAsync(
        TcmsDbContext db, string? automationKey, Guid? exceptCaseId, CancellationToken cancellationToken)
    {
        if (automationKey is null)
        {
            return new HashSet<string>();
        }

        var taken = await db.Set<TestCaseRow>().AsNoTracking()
            .AnyAsync(row => row.AutomationKey == automationKey && (exceptCaseId == null || row.Id != exceptCaseId), cancellationToken);
        return taken ? new HashSet<string>(StringComparer.Ordinal) { automationKey } : new HashSet<string>();
    }
}
