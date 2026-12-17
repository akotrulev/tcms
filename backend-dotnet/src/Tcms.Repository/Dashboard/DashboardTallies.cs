using TestCase = Tcms.Repository.Persistence.TestCase;
using Microsoft.EntityFrameworkCore;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Dashboard;

/// <summary>
/// The grouped counts a dashboard's breakdown panels are made of — the Java <c>DashboardTallies</c>. Each runs over the same predicate the case list uses
/// (<see cref="CaseSpecifications.Matching"/>), so a bar's segment is the number of cases the filter it carries would list: the drill-through and the count
/// cannot disagree. The matching cases are always a subquery tested with <c>Contains</c>, never a join.
/// </summary>
internal sealed class DashboardTallies(TcmsDbContext db)
{
    /// <summary>Cases per owner and lifecycle status; a case with no owner is in no bar.</summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, int>>> ByOwnerAsync(
        CaseQuery request, CaseScope scope, CancellationToken cancellationToken)
    {
        var rows = await db.Matching(request, scope)
            .Where(row => row.OwnerId != null)
            .GroupBy(row => new { Owner = row.OwnerId!.Value, row.LifecycleStatus })
            .Select(group => new Counted(group.Key.Owner, group.Key.LifecycleStatus, group.Count()))
            .ToListAsync(cancellationToken);
        return Nested(rows);
    }

    /// <summary>Cases per classification value and lifecycle status, for the given values only. A case carrying two values is counted under each.</summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, int>>> ByClassificationAsync(
        CaseQuery request, CaseScope scope, IReadOnlyCollection<Guid> valueIds, CancellationToken cancellationToken)
    {
        if (valueIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyDictionary<string, int>>();
        }

        var matching = db.Matching(request, scope).Select(row => row.Id);
        var values = valueIds.ToArray();
        var rows = await db.Set<CaseClassification>().AsNoTracking()
            .Join(db.Set<TestCase>(), classification => classification.CaseId, row => row.Id, (classification, row) => new { classification.ValueId, classification.CaseId, row.LifecycleStatus })
            .Where(pair => matching.Contains(pair.CaseId) && values.Contains(pair.ValueId))
            .GroupBy(pair => new { pair.ValueId, pair.LifecycleStatus })
            .Select(group => new Counted(group.Key.ValueId, group.Key.LifecycleStatus, group.Count()))
            .ToListAsync(cancellationToken);
        return Nested(rows);
    }

    /// <summary>Cases per classification value and last-result kind; a case that was never run (no kind) is in no count.</summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, int>>> ByClassificationAndLastRunAsync(
        CaseQuery request, CaseScope scope, IReadOnlyCollection<Guid> valueIds, CancellationToken cancellationToken)
    {
        if (valueIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyDictionary<string, int>>();
        }

        var matching = db.Matching(request, scope).Select(row => row.Id);
        var values = valueIds.ToArray();
        var rows = await db.Set<CaseClassification>().AsNoTracking()
            .Join(db.Set<CaseHealth>(), classification => classification.CaseId, health => health.CaseId, (classification, health) => new { classification.ValueId, classification.CaseId, health.LastStatusKind })
            .Where(pair => matching.Contains(pair.CaseId) && values.Contains(pair.ValueId) && pair.LastStatusKind != null)
            .GroupBy(pair => new { pair.ValueId, Kind = pair.LastStatusKind! })
            .Select(group => new Counted(group.Key.ValueId, group.Key.Kind, group.Count()))
            .ToListAsync(cancellationToken);
        return Nested(rows);
    }

    /// <summary>Cases per classification value, whatever their status or last result: what "never run" is the remainder of.</summary>
    public async Task<IReadOnlyDictionary<Guid, int>> TotalsByClassificationAsync(
        CaseQuery request, CaseScope scope, IReadOnlyCollection<Guid> valueIds, CancellationToken cancellationToken)
    {
        if (valueIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var matching = db.Matching(request, scope).Select(row => row.Id);
        var values = valueIds.ToArray();
        var rows = await db.Set<CaseClassification>().AsNoTracking()
            .Where(classification => matching.Contains(classification.CaseId) && values.Contains(classification.ValueId))
            .GroupBy(classification => classification.ValueId)
            .Select(group => new { ValueId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.ValueId, row => row.Count);
    }

    /// <summary>When each matching case created since <paramref name="since"/> was created.</summary>
    public Task<List<DateTime>> CreationTimesAsync(CaseQuery request, CaseScope scope, DateTime since, CancellationToken cancellationToken) =>
        db.Matching(request, scope)
            .Where(row => row.CreatedAt >= since)
            .Select(row => row.CreatedAt)
            .ToListAsync(cancellationToken);

    /// <summary>When each version after the first of a matching case was saved since <paramref name="since"/>: an edit, as opposed to the creation.</summary>
    public Task<List<DateTime>> EditTimesAsync(CaseQuery request, CaseScope scope, DateTime since, CancellationToken cancellationToken)
    {
        var matching = db.Matching(request, scope).Select(row => row.Id);
        return db.Set<TestCaseVersion>().AsNoTracking()
            .Where(version => matching.Contains(version.CaseId) && version.CreatedAt >= since && version.VersionNo > 1)
            .Select(version => version.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    private static Dictionary<Guid, IReadOnlyDictionary<string, int>> Nested(List<Counted> rows) =>
        rows.GroupBy(row => row.Key).ToDictionary(
            group => group.Key,
            group => (IReadOnlyDictionary<string, int>)group.ToDictionary(row => row.Kind, row => row.Count, StringComparer.Ordinal));

    private sealed record Counted(Guid Key, string Kind, int Count);
}
