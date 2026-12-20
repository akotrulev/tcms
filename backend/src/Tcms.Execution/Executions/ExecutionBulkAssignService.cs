using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Runs;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;

namespace Tcms.Execution.Executions;

/// <summary>
/// A selection of the checklist handed out in one act — the Java <c>ExecutionBulkAssignService</c>, gate <c>project:contribute</c>. A
/// preview and a commit compute the same answer, and only the commit writes it: one audit row per row moved, sharing one
/// operation id. A replay moves nothing, which is what stands in for an <c>Idempotency-Key</c>.
/// </summary>
internal sealed class ExecutionBulkAssignService(
    TcmsDbContext db,
    ProjectScope scope,
    ExecutionPeople people,
    ICaseFacts cases,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Contribute = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<ExecutionWrite> AssignAsync(
        Guid userId, Guid projectId, Guid runId, BulkAssignBody body, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await db.LiveRuns(projectId).AsNoTracking().SingleOrDefaultAsync(found => found.Id == runId, cancellationToken)
                is not { } run)
        {
            return new ExecutionWrite.NotFound();
        }

        var gate = await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return gate == ProjectScope.Gate.Denied ? new ExecutionWrite.Forbidden(false) : new ExecutionWrite.NotFound();
        }

        if (RunLifecycle.IsClosed(run.Status))
        {
            return new ExecutionWrite.RunClosed();
        }

        var errors = BulkAssignRules.Validate(body, await ActiveAmongAsync(BulkAssignRules.Candidates(body), cancellationToken));
        return errors.IsEmpty
            ? await ApplyAsync(userId, projectId, runId, body, cancellationToken)
            : new ExecutionWrite.Invalid(errors.ToDictionary());
    }

    private async Task<IReadOnlySet<Guid>> ActiveAmongAsync(IReadOnlyList<Guid> candidates, CancellationToken cancellationToken)
    {
        var active = new HashSet<Guid>();
        foreach (var candidate in candidates)
        {
            if (await people.IsActiveMemberAsync(CompanyId, candidate, cancellationToken))
            {
                active.Add(candidate);
            }
        }

        return active;
    }

    private async Task<ExecutionWrite> ApplyAsync(
        Guid userId, Guid projectId, Guid runId, BulkAssignBody body, CancellationToken cancellationToken)
    {
        var selection = BulkAssignRules.Distinct(body.ExecutionIds);
        var rows = await db.Set<TestExecutionRow>()
            .Where(row => row.ProjectId == projectId && row.RunId == runId && selection.Contains(row.Id))
            .ToListAsync(cancellationToken);
        var present = rows.Select(row => row.Id).ToHashSet();
        var pinned = await cases.PinnedCasesAsync([.. rows.Select(row => row.CaseVersionId).Distinct()], cancellationToken);
        // The run's order, not the request's: two callers listing one selection differently get one split.
        List<TestExecutionRow> ordered =
        [
            .. rows.OrderBy(row => pinned.GetValueOrDefault(row.CaseVersionId)?.KeySeq ?? long.MaxValue).ThenBy(row => row.Id),
        ];
        var destinations = BulkAssignRules.Destinations([.. ordered.Select(row => row.Id)], body);
        var names = await people.ResolveAsync(
            CompanyId, [.. destinations.Values.OfType<Guid>().Distinct()], cancellationToken);

        var now = time.GetUtcNow();
        var operationId = ids.NewId();
        var changed = new List<Changed>();
        var unchanged = new List<string>();
        foreach (var execution in ordered)
        {
            var to = destinations[execution.Id];
            var caseKey = pinned.GetValueOrDefault(execution.CaseVersionId)?.CaseKey ?? string.Empty;
            if (execution.AssigneeId == to)
            {
                unchanged.Add(caseKey);
                continue;
            }

            changed.Add(new Changed(to, names[to]?.DisplayName, caseKey, execution.Id));
            if (!body.Previewing)
            {
                var from = execution.AssigneeId;
                execution.AssignTo(to, now);
                db.Add(AssignmentAudit.Row(ids.NewId(), execution, userId, token.Token?.TokenId, from, to, now)
                    .PartOf(operationId));
            }
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ExecutionWrite.Stale();
        }

        return new ExecutionWrite.BulkAssigned(new ExecutionBulkResult(
            body.Previewing || changed.Count == 0 ? null : operationId,
            changed,
            body.Previewing,
            [.. selection.Where(id => !present.Contains(id))
                .Select(id => new Skipped2(id, "That execution is not part of this run."))],
            selection.Count,
            unchanged));
    }
}
