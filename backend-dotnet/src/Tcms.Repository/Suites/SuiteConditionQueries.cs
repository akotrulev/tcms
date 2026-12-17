using Microsoft.EntityFrameworkCore;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Suites;

/// <summary>The Java <c>SuiteConditionRepository.findForSuites</c> as an <see cref="IQueryable{T}"/>: shared by the render and the reconcile, so they cannot disagree about which rows exist.</summary>
internal static class SuiteConditionQueries
{
    /// <summary>
    /// The attachments of these suites that name a library entry, by position then id. An inline row has a null
    /// <c>condition_id</c> and is excluded: nothing renders it (every <c>CaseConditionRef</c> needs a title and the row has no
    /// column for one), and a reconcile that reached it would remove what the API can never show.
    /// </summary>
    public static IQueryable<SuiteCondition> LibraryAttachments(TcmsDbContext db, IReadOnlyCollection<Guid> suiteIds)
    {
        var ids = suiteIds.ToArray();
        return db.Set<SuiteCondition>()
            .Where(row => ids.Contains(row.SuiteId) && row.ConditionId != null)
            .OrderBy(row => row.Position).ThenBy(row => row.Id);
    }
}
