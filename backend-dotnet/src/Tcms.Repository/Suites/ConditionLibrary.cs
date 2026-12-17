using Microsoft.EntityFrameworkCore;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Suites;

/// <summary>
/// The two reads of the project's condition library that a suite needs (the Java <c>ConditionRepository.findLiveIdsInProject</c>
/// and <c>findLiveByIds</c>). The library's own writes and listing are the conditions task's (plan 027 B6).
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
}
