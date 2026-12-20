using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Runs;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Execution.Executions;

/// <summary>
/// One row of the checklist, given and taken back — the Java <c>ExecutionAssignmentService</c>, gate <c>project:contribute</c>. No
/// <c>If-Match</c>: an assignment and a verdict touch different fields.
/// </summary>
internal sealed class ExecutionAssignmentService(
    TcmsDbContext db,
    ProjectScope scope,
    ExecutionTargets targets,
    ResultStatuses statuses,
    ExecutionViews views,
    ExecutionPeople people,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Contribute = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<ExecutionWrite> AssignAsync(
        Guid userId,
        Guid projectId,
        Guid runId,
        Guid executionId,
        ExecutionAssigneeBody body,
        CancellationToken cancellationToken)
    {
        if (await targets.ResolveAsync(userId, projectId, runId, executionId, cancellationToken) is not { } target)
        {
            return new ExecutionWrite.NotFound();
        }

        var gate = await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return gate == ProjectScope.Gate.Denied ? new ExecutionWrite.Forbidden(false) : new ExecutionWrite.NotFound();
        }

        var (run, execution) = target;
        if (RunLifecycle.IsClosed(run.Status))
        {
            return new ExecutionWrite.RunClosed();
        }

        if (body.AssigneeId is { } assignee && !await people.IsActiveMemberAsync(CompanyId, assignee, cancellationToken))
        {
            return new ExecutionWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["assigneeId"] = ["That person is not a member of this company."],
            });
        }

        // The same person again is agreement: nothing is stamped and nothing audited.
        if (execution.AssigneeId != body.AssigneeId)
        {
            var now = time.GetUtcNow();
            var previous = execution.AssigneeId;
            execution.AssignTo(body.AssigneeId, now);
            db.Add(AssignmentAudit.Row(ids.NewId(), execution, userId, token.Token?.TokenId, previous, body.AssigneeId, now));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return new ExecutionWrite.Stale();
            }
        }

        var vocabulary = await statuses.ByIdAsync(projectId, cancellationToken);
        return new ExecutionWrite.Updated(await views.DetailAsync(CompanyId, execution, vocabulary, cancellationToken));
    }
}
