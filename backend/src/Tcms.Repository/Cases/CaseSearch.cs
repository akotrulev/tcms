using TestCase = Tcms.Repository.Persistence.TestCase;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Cases;

/// <summary>
/// The four reads over one predicate — the page, its total, and the facet tallies — the Java <c>CaseSearch</c>. Each takes the
/// <see cref="CaseQuery"/> and <see cref="CaseScope"/> and composes <see cref="CaseSpecifications.Matching"/> itself, so the page
/// and the total cannot be built from two predicates.
/// </summary>
internal sealed class CaseSearch(TcmsDbContext db)
{
    public Task<List<TestCase>> PageAsync(CaseQuery request, CaseScope scope, CancellationToken cancellationToken) =>
        db.Matching(request, scope)
            .OrderedBy(db, request.Sort)
            .Skip(request.Page * request.Size)
            .Take(request.Size)
            .ToListAsync(cancellationToken);

    public Task<int> TotalAsync(CaseQuery request, CaseScope scope, CancellationToken cancellationToken) =>
        db.Matching(request, scope).CountAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<string, int>> TallyAsync(
        CaseQuery request, CaseScope scope, FacetColumn column, CancellationToken cancellationToken)
    {
        var matching = db.Matching(request, scope);
        var rows = column switch
        {
            FacetColumn.LifecycleStatus => await matching.GroupBy(row => row.LifecycleStatus).Select(group => new Tally(group.Key, group.Count())).ToListAsync(cancellationToken),
            FacetColumn.AutomationStatus => await matching.GroupBy(row => row.AutomationStatus).Select(group => new Tally(group.Key, group.Count())).ToListAsync(cancellationToken),
            _ => await matching.GroupBy(row => row.Priority).Select(group => new Tally(group.Key, group.Count())).ToListAsync(cancellationToken),
        };
        return rows.ToDictionary(row => row.Value, row => row.Count, StringComparer.Ordinal);
    }

    /// <summary>
    /// How many matching cases raise each signal, in one query over <c>case_health</c>. A case with no health row raises none and
    /// is counted nowhere; a signal nobody raises is 0, not absent.
    /// </summary>
    public async Task<IReadOnlyDictionary<HealthSignal, int>> TallyHealthAsync(
        CaseQuery request, CaseScope scope, CancellationToken cancellationToken)
    {
        var matching = db.Matching(request, scope).Select(row => row.Id);
        var totals = await db.Set<CaseHealth>().AsNoTracking()
            .Where(health => matching.Contains(health.CaseId))
            .GroupBy(_ => 1)
            .Select(group => new HealthTotals(
                group.Count(health => health.OutdatedSpecChanged),
                group.Count(health => health.StaleApproval),
                group.Count(health => health.ConditionDrift),
                group.Count(health => health.StaleAutomation),
                group.Count(health => health.NeverExecuted),
                group.Count(health => health.LongUnexecuted),
                group.Count(health => health.Unlinked),
                group.Count(health => health.FailingRepeatedly),
                group.Count(health => health.Orphaned),
                group.Count(health => health.UndeclaredAutomation),
                group.Count(health => health.Incomplete)))
            .SingleOrDefaultAsync(cancellationToken) ?? HealthTotals.None;
        return totals.BySignal();
    }

    public enum FacetColumn
    {
        LifecycleStatus,
        AutomationStatus,
        Priority,
    }

    private sealed record Tally(string Value, int Count);

    /// <summary>One count per signal, in the Java enum's order. Grouping an empty set returns no row, which is every count zero.</summary>
    internal sealed record HealthTotals(
        int OutdatedSpecChanged,
        int StaleApproval,
        int ConditionDrift,
        int StaleAutomation,
        int NeverExecuted,
        int LongUnexecuted,
        int Unlinked,
        int FailingRepeatedly,
        int Orphaned,
        int UndeclaredAutomation,
        int Incomplete)
    {
        public static HealthTotals None { get; } = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

        public IReadOnlyDictionary<HealthSignal, int> BySignal() => new Dictionary<HealthSignal, int>
        {
            [HealthSignal.OUTDATED_SPEC_CHANGED] = OutdatedSpecChanged,
            [HealthSignal.STALE_APPROVAL] = StaleApproval,
            [HealthSignal.CONDITION_DRIFT] = ConditionDrift,
            [HealthSignal.STALE_AUTOMATION] = StaleAutomation,
            [HealthSignal.NEVER_EXECUTED] = NeverExecuted,
            [HealthSignal.LONG_UNEXECUTED] = LongUnexecuted,
            [HealthSignal.UNLINKED] = Unlinked,
            [HealthSignal.FAILING_REPEATEDLY] = FailingRepeatedly,
            [HealthSignal.ORPHANED] = Orphaned,
            [HealthSignal.UNDECLARED_AUTOMATION] = UndeclaredAutomation,
            [HealthSignal.INCOMPLETE] = Incomplete,
        };
    }
}
