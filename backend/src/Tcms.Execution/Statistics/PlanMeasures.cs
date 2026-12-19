using Tcms.Execution.Plans;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Execution.Statistics;

/// <summary>
/// What the plan list shows beside a plan — the Java <c>PlanStats</c>. The pass rate is over the scope and is null when nothing in
/// scope has a result (zero would say every case failed); coverage is null for an empty scope; a criterion nobody can evaluate
/// is not met.
/// </summary>
internal sealed record PlanMeasures(double? PassRate, double? Coverage, int ExitCriteriaMet, int ExitCriteriaTotal)
{
    public static PlanMeasures Of(
        IReadOnlyList<Criterion> exit, IReadOnlySet<Guid> inScope, IReadOnlyDictionary<Guid, LatestResult> results)
    {
        if (inScope.Count == 0)
        {
            return new PlanMeasures(null, null, 0, exit.Count);
        }

        // Counted over the scope, not over the query's rows: a narrowed plan still has results for cases it dropped.
        var recorded = inScope.Where(results.ContainsKey).Select(caseId => results[caseId]).ToList();
        var passed = recorded.Count(result => ContractEnum.Parse<StatusKind>(result.LatestKind) == StatusKind.PASSED);
        var coverage = recorded.Count(result => result.Covered) * 100.0 / inScope.Count;
        var evaluated = PlanCriteria.Evaluate(exit, PlanAggregation.Actuals(passed, inScope.Count, coverage));
        return new PlanMeasures(
            recorded.Count == 0 ? null : passed * 100.0 / inScope.Count,
            coverage,
            evaluated.Count(criterion => criterion.Met == true),
            evaluated.Count);
    }
}
