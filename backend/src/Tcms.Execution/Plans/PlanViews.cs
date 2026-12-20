using Tcms.Execution.Statistics;
using Tcms.Http;
using Tcms.Http.Contract;
using ConfigurationView = Tcms.Http.Contract.Configuration;
using PlanView = Tcms.Http.Contract.TestPlan;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.Plans;

/// <summary>A plan as the API serves it, one rendering for the list, the detail and the write that made it.</summary>
internal static class PlanViews
{
    public static PlanView Render(
        TestPlanRow plan,
        long caseCount,
        IReadOnlyDictionary<string, long> sectionCounts,
        PlanScope scope,
        IReadOnlyList<ConfigurationView> configurations,
        PlanMeasures measures) =>
        new(
            plan.ArchivedAt is not null,
            checked((int)caseCount),
            scope.CaseIds,
            configurations,
            measures.Coverage,
            plan.CurrentVersionNo,
            plan.Description,
            PlanCriteria.Parse(plan.EntryCriteria),
            PlanCriteria.Parse(plan.ExitCriteria),
            measures.ExitCriteriaMet,
            measures.ExitCriteriaTotal,
            plan.Id,
            plan.Key,
            checked((int)plan.KeySeq),
            checked((int)plan.LockVersion),
            plan.MilestoneDate is { } date ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null,
            plan.MilestoneName,
            plan.Name,
            plan.OutOfScopeText,
            measures.PassRate,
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
