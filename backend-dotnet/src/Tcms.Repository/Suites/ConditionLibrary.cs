using Microsoft.EntityFrameworkCore;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Suites;

/// <summary>
/// The reads of the project's condition library (the Java <c>ConditionRepository</c>): the two a suite needs (<c>findLiveIdsInProject</c>
/// and <c>findLiveByIds</c>, B2) and the three the library's own endpoints add (<c>findLibrary</c>, <c>findLiveInProject</c> and the two usage
/// counts, B6). One class, so a case, a suite and the library cannot disagree about what "live in this project" means.
/// </summary>
internal sealed class ConditionLibrary(TcmsDbContext db)
{
    /// <summary>
    /// Which of <paramref name="submitted"/> are live entries of <em>this project</em>. The project predicate is not optional on
    /// anything that resolves caller input: a sibling project's id satisfies the FK and RLS alike. Empty in, empty out, never an
    /// empty <c>IN ()</c>.
    /// </summary>
    public async Task<IReadOnlySet<Guid>> LiveIdsInProjectAsync(
        Guid projectId, IReadOnlyCollection<Guid> submitted, CancellationToken cancellationToken)
    {
        if (submitted.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var ids = submitted.ToArray();
        return (await db.Set<Condition>().AsNoTracking()
            .Where(condition => condition.ProjectId == projectId && condition.DeletedAt == null && ids.Contains(condition.Id))
            .Select(condition => condition.Id)
            .ToListAsync(cancellationToken)).ToHashSet();
    }

    /// <summary>
    /// The live entries among already-attached ids: the attachment itself is the proof of reachability, so no project predicate. A
    /// retired entry is absent.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, Condition>> LiveByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, Condition>();
        }

        var wanted = ids.ToArray();
        return await db.Set<Condition>().AsNoTracking()
            .Where(condition => condition.DeletedAt == null && wanted.Contains(condition.Id))
            .ToDictionaryAsync(condition => condition.Id, cancellationToken);
    }

    /// <summary>
    /// The project's live entries whose role is one of <paramref name="types"/> and whose lower-cased title matches <paramref name="needle"/>,
    /// by title then id. A <c>LIKE</c> over the title, never the search vector (plan 027 D3), with <see cref="Conditions.ConditionQuery.Escape"/>
    /// as its escape character.
    /// </summary>
    public async Task<IReadOnlyList<Condition>> FindLibraryAsync(
        Guid projectId, IReadOnlyList<string> types, string needle, CancellationToken cancellationToken)
    {
        var roles = types.ToArray();
        return await db.Set<Condition>().AsNoTracking()
            .Where(condition => condition.ProjectId == projectId
                && condition.DeletedAt == null
                && roles.Contains(condition.Type)
                && EF.Functions.Like(condition.Title.ToLower(), needle, Conditions.ConditionQuery.Escape))
            .OrderBy(condition => condition.Title).ThenBy(condition => condition.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The entry, tracked, when it is live and in <em>this project</em>. Resolving by id alone would be scoped to the company, so a sibling
    /// project's entry would pass the filter and RLS alike and a caller could edit a library they hold no grant on.
    /// </summary>
    public Task<Condition?> FindLiveInProjectAsync(Guid projectId, Guid conditionId, CancellationToken cancellationToken) =>
        db.Set<Condition>().FirstOrDefaultAsync(
            condition => condition.Id == conditionId && condition.ProjectId == projectId && condition.DeletedAt == null, cancellationToken);

    /// <summary>
    /// The project's live entries the <c>.feature</c> import owns among <paramref name="importedKeys"/> (the Java <c>findLiveImportedInProject</c>),
    /// tracked: the import may re-title one. Empty in, empty out.
    /// </summary>
    public async Task<IReadOnlyList<Condition>> FindLiveImportedInProjectAsync(
        Guid projectId, IReadOnlyCollection<string> importedKeys, CancellationToken cancellationToken)
    {
        if (importedKeys.Count == 0)
        {
            return [];
        }

        var keys = importedKeys.ToArray();
        return await db.Set<Condition>()
            .Where(condition => condition.ProjectId == projectId && condition.DeletedAt == null && condition.ImportedKey != null && keys.Contains(condition.ImportedKey))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// How many distinct live cases attach each entry <em>directly</em>, and how many distinct live suites do. Derived, never the stored
    /// <c>usage_count</c>, which stays at its default; an entry nothing attaches has no row in a <c>GROUP BY</c>, so the caller defaults it
    /// to zero. Two queries for the whole page rather than one per row.
    /// </summary>
    public async Task<(IReadOnlyDictionary<Guid, int> Cases, IReadOnlyDictionary<Guid, int> Suites)> UsageOfAsync(
        IReadOnlyCollection<Guid> conditionIds, CancellationToken cancellationToken)
    {
        if (conditionIds.Count == 0)
        {
            return (new Dictionary<Guid, int>(), new Dictionary<Guid, int>());
        }

        var wanted = conditionIds.ToArray();
        var cases = await (
            from attachment in db.Set<CaseCondition>()
            join testCase in db.Set<TestCase>() on attachment.CaseId equals testCase.Id
            where testCase.DeletedAt == null && attachment.ConditionId != null && wanted.Contains(attachment.ConditionId.Value)
            select new { ConditionId = attachment.ConditionId!.Value, attachment.CaseId })
            .Distinct()
            .GroupBy(pair => pair.ConditionId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);
        var suites = await (
            from attachment in db.Set<SuiteCondition>()
            join suite in db.Set<Suite>() on attachment.SuiteId equals suite.Id
            where suite.DeletedAt == null && attachment.ConditionId != null && wanted.Contains(attachment.ConditionId.Value)
            select new { ConditionId = attachment.ConditionId!.Value, attachment.SuiteId })
            .Distinct()
            .GroupBy(pair => pair.ConditionId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);
        return (cases, suites);
    }
}
