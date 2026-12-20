using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Plans;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy.Persistence;
using CaseStatusView = Tcms.Http.Contract.CaseStatus;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.Statistics;

/// <summary>
/// Where a plan stands — the Java <c>PlanStatisticsService</c>. The latest policies read <c>plan_snapshot</c> when it is complete;
/// otherwise, and for the other two, the figures are computed from the executions and <c>computedAt</c> is null. The denominator
/// is the plan's own scope either way. It takes the user as a value: it is also read with no HTTP request.
/// </summary>
internal sealed class PlanStatisticsService(
    TcmsDbContext db,
    ProjectScope scope,
    ICaseFacts cases,
    ResultStatuses statuses,
    ExecutionViews views,
    ConfigurationService configurations,
    RollupFacts rollups,
    TimeProvider time) : IPlanStatistics
{
    public async Task<PlanStatistics?> StatisticsAsync(
        Guid userId, Guid projectId, Guid planId, AggregationPolicy policy, CancellationToken cancellationToken)
    {
        using var activity = ExecutionTelemetry.Source.StartActivity(ExecutionTelemetry.PlanStatisticsSpan);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag("policy", policy.ToString());
        try
        {
            if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
                || await db.Set<TestPlanRow>().AsNoTracking().SingleOrDefaultAsync(
                        plan => plan.Id == planId && plan.ProjectId == projectId && plan.DeletedAt == null, cancellationToken)
                    is not { } found)
            {
                activity?.SetTag(TelemetryAttributes.Outcome, "not_found");
                return null;
            }

            activity?.SetTag(TelemetryAttributes.CompanyId, found.CompanyId);
            var statistics = await ComputeAsync(found, policy, activity, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, "success");
            return statistics;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<PlanStatistics> ComputeAsync(
        TestPlanRow plan, AggregationPolicy policy, Activity? activity, CancellationToken cancellationToken)
    {
        var planScope = await cases.CasesInPlanScopeAsync(plan.ProjectId, plan.Id, cancellationToken);
        var inScope = planScope.Select(scoped => scoped.Id).ToHashSet();
        var byId = await statuses.ByIdAsync(plan.ProjectId, cancellationToken);

        var snapshot = await UsableSnapshotAsync(plan, policy, inScope, cancellationToken);
        var fromRollup = snapshot.Count > 0;
        activity?.SetTag("source", fromRollup ? "rollup" : "live");
        var rows = fromRollup
            ? await RollupRowsAsync(plan, inScope, snapshot, cancellationToken)
            : await LiveRowsAsync(plan, inScope, byId, cancellationToken);

        // Resolved once and shared by every breakdown, so the headline and the tables cannot disagree about a case.
        var contributions = PlanAggregation.Resolve(rows, policy);
        var covered = PlanAggregation.Covered(rows);
        var touched = PlanAggregation.Touched(rows);
        var counts = PlanAggregation.Counts(contributions, planScope.Count - touched.Count);
        var coverage = PlanAggregation.CoveragePercent(covered.Count, planScope.Count);
        var latest = PlanAggregation.LatestExecutionAt(rows);
        var names = (await configurations.OfAsync(plan.ProjectId, cancellationToken)).ToDictionary(found => found.Id, found => found.Name);

        return new PlanStatistics(
            policy,
            await BlockersAsync(plan.CompanyId, contributions, byId, cancellationToken),
            PlanAggregation.ByConfiguration(rows, policy, planScope.Count, names),
            PlanAggregation.BySuite(planScope, contributions, touched),
            PlanAggregation.ComputedAt(snapshot),
            counts,
            coverage,
            PlanCriteria.Evaluate(
                PlanCriteria.Parse(plan.ExitCriteria), PlanAggregation.Actuals(counts.Passed, counts.Total, coverage)),
            latest,
            PlanAggregation.NotRun(planScope, covered),
            plan.Id,
            plan.Key,
            plan.Name,
            plan.CurrentVersionNo,
            PlanAggregation.IsStale(latest, time.GetUtcNow()),
            fromRollup
                ? PlanAggregation.TrendOf(await rollups.PlanTrendAsync(plan.Id, cancellationToken))
                : PlanAggregation.TrendOf(rows));
    }

    /// <summary>The plan's rollup rows, or none when the policy cannot use them or they do not cover every recorded case.</summary>
    private async Task<IReadOnlyList<PlanSnapshotRow>> UsableSnapshotAsync(
        TestPlanRow plan, AggregationPolicy policy, HashSet<Guid> inScope, CancellationToken cancellationToken)
    {
        if (!PlanAggregation.ServedFromRollup(policy))
        {
            return [];
        }

        var snapshot = await rollups.PlanSnapshotAsync(plan.Id, cancellationToken);
        if (snapshot.Count == 0)
        {
            return [];
        }

        var recorded = await PlanExecutions(plan)
            .Where(row => row.Execution.StatusId != null)
            .Select(row => row.Execution.CaseId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return PlanAggregation.IsComplete(inScope, snapshot, recorded) ? snapshot : [];
    }

    /// <summary>The executions of the plan's runs, a deleted run's left out: its results are not where the plan stands.</summary>
    private IQueryable<PlanExecution> PlanExecutions(TestPlanRow plan) =>
        db.Set<TestExecutionRow>().AsNoTracking()
            .Where(execution => execution.ProjectId == plan.ProjectId)
            .Join(
                db.Set<TestRunRow>().Where(run => run.PlanId == plan.Id && run.DeletedAt == null),
                execution => execution.RunId,
                run => run.Id,
                (execution, run) => new PlanExecution { Execution = execution, Run = run });

    private async Task<IReadOnlyList<PlanRow>> LiveRowsAsync(
        TestPlanRow plan, HashSet<Guid> inScope, IReadOnlyDictionary<Guid, CaseStatusView> byId, CancellationToken cancellationToken)
    {
        var rows = await PlanExecutions(plan).ToListAsync(cancellationToken);
        return
        [
            .. rows.Where(row => inScope.Contains(row.Execution.CaseId))
                .Select(row => new PlanRow(
                    row.Execution.Id,
                    row.Execution.CaseId,
                    ExecutionViews.KindOf(row.Execution.StatusId, byId),
                    Instant.Of(row.Execution.ExecutedAt),
                    row.Run.Id,
                    row.Run.Key,
                    row.Run.ConfigurationId,
                    Instant.Of(row.Run.StartedAt))),
        ];
    }

    /// <summary>
    /// The rollup's recorded results plus the live checklist rows nobody has recorded, without which a configuration whose run is
    /// open and empty would vanish. The scope is applied again: the rollup is pruned on the scheduler's clock.
    /// </summary>
    private async Task<IReadOnlyList<PlanRow>> RollupRowsAsync(
        TestPlanRow plan, HashSet<Guid> inScope, IReadOnlyList<PlanSnapshotRow> snapshot, CancellationToken cancellationToken)
    {
        var unrecorded = await PlanExecutions(plan).Where(row => row.Execution.StatusId == null).ToListAsync(cancellationToken);
        return
        [
            .. snapshot.Where(row => inScope.Contains(row.CaseId))
                .Select(row => new PlanRow(
                    row.ExecutionId,
                    row.CaseId,
                    ContractEnum.Parse<StatusKind>(row.StatusKind),
                    Instant.Of(row.ExecutedAt),
                    RunId: null,
                    RunKey: null,
                    row.ConfigurationId,
                    RunStartedAt: null)),
            .. unrecorded.Where(row => inScope.Contains(row.Execution.CaseId))
                .Select(row => new PlanRow(
                    row.Execution.Id,
                    row.Execution.CaseId,
                    StatusKind.UNTESTED,
                    ExecutedAt: null,
                    row.Run.Id,
                    row.Run.Key,
                    row.Run.ConfigurationId,
                    Instant.Of(row.Run.StartedAt))),
        ];
    }

    /// <summary>The failed and blocked results behind the counts, read by id so both sources render one list.</summary>
    private async Task<IReadOnlyList<TestExecutionSummary>> BlockersAsync(
        Guid companyId,
        IReadOnlyList<PlanRow> contributions,
        IReadOnlyDictionary<Guid, CaseStatusView> byId,
        CancellationToken cancellationToken)
    {
        Guid[] blocking = [.. contributions.Where(row => row.Kind is StatusKind.FAILED or StatusKind.BLOCKED).Select(row => row.ExecutionId)];
        if (blocking.Length == 0)
        {
            return [];
        }

        var failing = await db.Set<TestExecutionRow>().AsNoTracking()
            .Where(execution => blocking.Contains(execution.Id))
            .OrderBy(execution => execution.Id)
            .ToListAsync(cancellationToken);
        return await views.RenderAsync(companyId, failing, byId, cancellationToken);
    }

    private sealed class PlanExecution
    {
        public required TestExecutionRow Execution { get; init; }

        public required TestRunRow Run { get; init; }
    }
}
