using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using CaseStatusView = Tcms.Http.Contract.CaseStatus;
using ConfigurationView = Tcms.Http.Contract.Configuration;
using RunView = Tcms.Http.Contract.TestRun;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.Runs;

/// <summary>
/// The run list and detail — the Java <c>RunService</c>. Both are behind the project read gate. The counts are computed from the
/// executions, so they cannot lag a recorded result; a page costs the same handful of queries as one run.
/// </summary>
internal sealed class RunService(
    TcmsDbContext db,
    ProjectScope scope,
    ResultStatuses statuses,
    ExecutionViews executions,
    ExecutionPeople people,
    ConfigurationService configurations,
    ICompanyContext companyContext) : IRunService
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>
    /// The project's runs, newest key first; null (a 404) when the caller may not see the project. The filters narrow and never
    /// resolve: another project's plan id is an empty list, not a 404 that would confirm it exists.
    /// </summary>
    public async Task<IReadOnlyList<RunView>?> ListAsync(
        Guid userId, Guid projectId, Guid? planId, string? releaseVersion, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        var query = db.LiveRuns(projectId).AsNoTracking();
        if (planId is not null)
        {
            query = query.Where(run => run.PlanId == planId);
        }

        // `releaseVersion=` is a cleared filter, not a release named "".
        if (!string.IsNullOrWhiteSpace(releaseVersion))
        {
            query = query.Where(run => run.ReleaseVersion == releaseVersion);
        }

        var rows = await query.OrderByDescending(run => run.KeySeq).ThenBy(run => run.Id).ToListAsync(cancellationToken);
        return rows.Count == 0
            ? []
            : await RenderAsync(projectId, rows, await statuses.ByIdAsync(projectId, cancellationToken), cancellationToken);
    }

    /// <summary>One run with its checklist; null for every way it can be unreachable.</summary>
    public async Task<TestRunDetail?> FindOneAsync(Guid userId, Guid projectId, Guid runId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await db.LiveRuns(projectId).AsNoTracking().SingleOrDefaultAsync(run => run.Id == runId, cancellationToken)
                is not { } found)
        {
            return null;
        }

        var byId = await statuses.ByIdAsync(projectId, cancellationToken);
        var view = (await RenderAsync(projectId, [found], byId, cancellationToken))[0];
        var rows = await db.Set<TestExecutionRow>().AsNoTracking()
            .Where(execution => execution.ProjectId == projectId && execution.RunId == runId)
            .OrderBy(execution => execution.CaseId).ThenBy(execution => execution.Id)
            .ToListAsync(cancellationToken);
        return new TestRunDetail(
            view.Branch,
            view.BuildNumber,
            view.CommitSha,
            view.CompletedAt,
            view.Configuration,
            view.Counts,
            view.CreatedBy,
            await executions.RenderAsync(CompanyId, rows, byId, cancellationToken),
            view.Id,
            view.Key,
            view.Name,
            view.PlanId,
            view.PlanKey,
            view.ReleaseStack,
            view.ReleaseVersion,
            view.ScopeRequest,
            view.Source,
            view.StartedAt,
            view.Status);
    }

    /// <summary>One run, as the API serves it. Ungated: the caller has already passed a gate for its project.</summary>
    public async Task<RunView> ViewOfAsync(TestRunRow run, CancellationToken cancellationToken) =>
        (await RenderAsync(run.ProjectId, [run], await statuses.ByIdAsync(run.ProjectId, cancellationToken), cancellationToken))[0];

    private async Task<IReadOnlyList<RunView>> RenderAsync(
        Guid projectId,
        List<TestRunRow> rows,
        IReadOnlyDictionary<Guid, CaseStatusView> byId,
        CancellationToken cancellationToken)
    {
        var context = await ContextOfAsync(projectId, rows, byId, cancellationToken);
        return [.. rows.Select(run => View(run, context))];
    }

    private async Task<PageContext> ContextOfAsync(
        Guid projectId,
        List<TestRunRow> rows,
        IReadOnlyDictionary<Guid, CaseStatusView> byId,
        CancellationToken cancellationToken)
    {
        Guid[] planIds = [.. rows.Select(run => run.PlanId).OfType<Guid>().Distinct()];
        var planKeys = planIds.Length == 0
            ? []
            : await db.Set<TestPlanRow>().AsNoTracking()
                .Where(plan => planIds.Contains(plan.Id))
                .ToDictionaryAsync(plan => plan.Id, plan => plan.Key, cancellationToken);
        var environments = (await configurations.OfAsync(projectId, cancellationToken)).ToDictionary(found => found.Id);

        Guid[] runIds = [.. rows.Select(run => run.Id)];
        var tallies = await db.Set<TestExecutionRow>()
            .Where(execution => runIds.Contains(execution.RunId))
            .GroupBy(execution => new { execution.RunId, execution.StatusId })
            .Select(group => new { group.Key.RunId, group.Key.StatusId, Count = group.Count() })
            .ToListAsync(cancellationToken);
        var counts = tallies.ToLookup(tally => tally.RunId, tally => (tally.StatusId, tally.Count));

        Guid[] creatorIds = [.. rows.Select(run => run.CreatedBy).OfType<Guid>().Distinct()];
        var creators = await people.ResolveAsync(CompanyId, creatorIds, cancellationToken);
        return new PageContext(planKeys, environments, byId, counts, creators);
    }

    private static RunView View(TestRunRow run, PageContext context) =>
        new(
            run.Branch,
            run.BuildNumber,
            run.CommitSha,
            Instant.Of(run.CompletedAt),
            // A NOT NULL foreign key to a project-scoped row: a miss is a broken invariant, and the contract has no null here.
            context.Configurations.GetValueOrDefault(run.ConfigurationId)
                ?? throw new InvalidOperationException($"Run {run.Key} names a configuration outside its project."),
            ExecutionViews.Tally(context.Counts[run.Id], context.Statuses),
            context.Creators[run.CreatedBy],
            run.Id,
            run.Key,
            run.Name,
            run.PlanId,
            run.PlanId is { } planId ? context.PlanKeys.GetValueOrDefault(planId) : null,
            run.ReleaseStack,
            run.ReleaseVersion,
            RunScopeDocument.Read(run.ScopeRequest),
            ContractEnum.Parse<TestRunSource>(run.Source),
            Instant.Of(run.StartedAt),
            ContractEnum.Parse<TestRunStatus>(run.Status));

    private sealed record PageContext(
        IReadOnlyDictionary<Guid, string> PlanKeys,
        IReadOnlyDictionary<Guid, ConfigurationView> Configurations,
        IReadOnlyDictionary<Guid, CaseStatusView> Statuses,
        ILookup<Guid, (Guid? StatusId, int Count)> Counts,
        ExecutionPeople.PeopleIndex Creators);
}
