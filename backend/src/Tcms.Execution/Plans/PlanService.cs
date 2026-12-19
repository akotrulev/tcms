using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Execution.Statistics;
using Tcms.Tenancy.Persistence;
using PlanView = Tcms.Http.Contract.TestPlan;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.Plans;

/// <summary>
/// The plan list and detail — the Java <c>PlanService</c>. Both are behind the project read gate, and a deleted plan is in
/// neither. A page costs the same handful of queries as one plan.
/// </summary>
internal sealed class PlanService(
    TcmsDbContext db, ProjectScope scope, ICaseFacts cases, ConfigurationService configurations, PlanListStatistics statistics)
{
    /// <summary>The project's plans, newest key first; null (a 404) when the caller may not see the project.</summary>
    public async Task<IReadOnlyList<PlanView>?> ListAsync(Guid userId, Guid projectId, bool includeArchived, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        var rows = await Live(projectId)
            .Where(plan => includeArchived || plan.ArchivedAt == null)
            .OrderByDescending(plan => plan.KeySeq).ThenBy(plan => plan.Id)
            .ToListAsync(cancellationToken);
        return await RenderAsync(projectId, rows, cancellationToken);
    }

    public async Task<PlanView?> FindOneAsync(Guid userId, Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        await scope.IsVisibleAsync(userId, projectId, cancellationToken)
        && await Live(projectId).SingleOrDefaultAsync(plan => plan.Id == planId, cancellationToken) is { } found
            ? await ViewOfAsync(found, cancellationToken)
            : null;

    /// <summary>One plan, as the API serves it. Ungated: the caller has already passed a gate for its project.</summary>
    public async Task<PlanView> ViewOfAsync(TestPlanRow plan, CancellationToken cancellationToken) =>
        (await RenderAsync(plan.ProjectId, [plan], cancellationToken))[0];

    private IQueryable<TestPlanRow> Live(Guid projectId) =>
        db.Set<TestPlanRow>().AsNoTracking().Where(plan => plan.ProjectId == projectId && plan.DeletedAt == null);

    private async Task<IReadOnlyList<PlanView>> RenderAsync(Guid projectId, List<TestPlanRow> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var planIds = rows.Select(plan => plan.Id).ToArray();
        var caseCounts = await cases.CaseCountsByPlanAsync(projectId, planIds, cancellationToken);
        var sectionCounts = await cases.CaseCountsBySectionAsync(projectId, planIds, cancellationToken);
        var scopes = (await db.Set<PlanScopeItem>().AsNoTracking()
                .Where(item => planIds.Contains(item.PlanId))
                .ToListAsync(cancellationToken))
            .GroupBy(item => item.PlanId)
            .ToDictionary(group => group.Key, PlanScope.OfItems);
        var projectConfigurations = await configurations.OfAsync(projectId, cancellationToken);
        var measures = await statistics.ForPlansAsync(projectId, rows, cancellationToken);
        return
        [
            .. rows.Select(plan => PlanViews.Render(
                plan,
                caseCounts.GetValueOrDefault(plan.Id),
                sectionCounts.GetValueOrDefault(plan.Id) ?? new Dictionary<string, long>(),
                scopes.GetValueOrDefault(plan.Id) ?? PlanScope.Empty(),
                projectConfigurations,
                measures[plan.Id])),
        ];
    }
}
