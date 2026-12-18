using Tcms.Http;
using Tcms.Http.Contract;
using ConfigurationView = Tcms.Http.Contract.Configuration;
using PlanView = Tcms.Http.Contract.TestPlan;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.Plans;

/// <summary>A plan as the API serves it, one rendering for the list, the detail and the write that made it.</summary>
internal static class PlanViews
{
    /// <summary>
    /// <c>passRate</c> and <c>coverage</c> are null and no exit criterion is met until the list statistics land (plan 028 B7, D20).
    /// </summary>
    public static PlanView Render(
        TestPlanRow plan,
        long caseCount,
        IReadOnlyDictionary<string, long> sectionCounts,
        PlanScope scope,
        IReadOnlyList<ConfigurationView> configurations)
    {
        var exit = PlanCriteria.Parse(plan.ExitCriteria);
        return new PlanView(
            plan.ArchivedAt is not null,
            checked((int)caseCount),
            scope.CaseIds,
            configurations,
            coverage: null,
            plan.CurrentVersionNo,
            plan.Description,
            PlanCriteria.Parse(plan.EntryCriteria),
            exit,
            exitCriteriaMet: 0,
            exit.Count,
            plan.Id,
            plan.Key,
            checked((int)plan.KeySeq),
            checked((int)plan.LockVersion),
            plan.MilestoneDate is { } date ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null,
            plan.MilestoneName,
            plan.Name,
            plan.OutOfScopeText,
            passRate: null,
            plan.ScopeText,
            [.. scope.Sections.Select(section => new PlanSection(
                checked((int)sectionCounts.GetValueOrDefault(section.Name)),
                section.CaseIds,
                section.Name,
                section.Position,
                section.SuiteIds,
                section.Tags))],
            ContractEnum.Parse<TestPlanSummaryStatus>(plan.Status),
            scope.SuiteIds,
            scope.Tags);
    }
}
