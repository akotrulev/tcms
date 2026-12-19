using System.Linq.Expressions;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;

namespace Tcms.Repository.Cases;

/// <summary>
/// The health signals: for each, the column that raises it and its severity — the Java <c>HealthSignal</c>. The order is the
/// Java enum's, which is the order the facet group lists them in; the contract enum declares them in another.
/// </summary>
/// <remarks>
/// The column is an expression over <see cref="CaseHealth"/>, so a signal that names no column does not compile. What the
/// compiler cannot check is that no two signals share one: a copy-paste makes the filter select one set of cases while the
/// chips on those cases claim another signal. <c>HealthSignalsTests</c> checks it.
/// </remarks>
internal static class HealthSignals
{
    public sealed record Entry(HealthSignal Signal, HealthSignalSeverity Severity, Expression<Func<CaseHealth, bool>> Column)
    {
        public string Attribute => ((MemberExpression)Column.Body).Member.Name;

        public Func<CaseHealth, bool> IsRaised { get; } = Column.Compile();
    }

    public static IReadOnlyList<Entry> All { get; } =
    [
        new(HealthSignal.OUTDATED_SPEC_CHANGED, HealthSignalSeverity.ERROR, health => health.OutdatedSpecChanged),
        new(HealthSignal.STALE_APPROVAL, HealthSignalSeverity.WARNING, health => health.StaleApproval),
        new(HealthSignal.CONDITION_DRIFT, HealthSignalSeverity.ERROR, health => health.ConditionDrift),
        new(HealthSignal.STALE_AUTOMATION, HealthSignalSeverity.ERROR, health => health.StaleAutomation),
        new(HealthSignal.NEVER_EXECUTED, HealthSignalSeverity.WARNING, health => health.NeverExecuted),
        new(HealthSignal.LONG_UNEXECUTED, HealthSignalSeverity.WARNING, health => health.LongUnexecuted),
        new(HealthSignal.UNLINKED, HealthSignalSeverity.INFO, health => health.Unlinked),
        new(HealthSignal.FAILING_REPEATEDLY, HealthSignalSeverity.WARNING, health => health.FailingRepeatedly),
        new(HealthSignal.ORPHANED, HealthSignalSeverity.INFO, health => health.Orphaned),
        new(HealthSignal.UNDECLARED_AUTOMATION, HealthSignalSeverity.WARNING, health => health.UndeclaredAutomation),
        new(HealthSignal.INCOMPLETE, HealthSignalSeverity.INFO, health => health.Incomplete),
    ];

    /// <summary>Most severe first; equal severities keep the Java enum's order, which <see cref="Enumerable.OrderBy{TSource,TKey}(IEnumerable{TSource},Func{TSource,TKey})"/> does because it is stable.</summary>
    public static IReadOnlyList<RaisedSignal> Rank(IEnumerable<Entry> raised) =>
        [.. raised.OrderBy(entry => entry.Severity).Select(entry => new RaisedSignal(entry.Severity, entry.Signal))];

    public static Entry Of(HealthSignal signal) => All.Single(entry => entry.Signal == signal);

    /// <summary>One predicate over <see cref="CaseHealth"/> true when any of <paramref name="signals"/> is raised: OR within the list, as every multi-valued filter is.</summary>
    public static Expression<Func<CaseHealth, bool>> AnyOf(IEnumerable<HealthSignal> signals)
    {
        var health = Expression.Parameter(typeof(CaseHealth), "health");
        var any = signals
            .Select(signal => (Expression)Expression.Property(health, Of(signal).Attribute))
            .Aggregate(Expression.OrElse);
        return Expression.Lambda<Func<CaseHealth, bool>>(any, health);
    }
}
