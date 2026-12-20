using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.Runs;

/// <summary>
/// Cloning one run — the Java <c>RunCloneService</c>: the source as a create request, handed to <see cref="RunCreateService"/>.
/// No result, evidence, defect link or timestamp can come across, because a create request names none; the gate, the
/// <c>Idempotency-Key</c> and the approval policy are the create's. The clone copies the cases the source materialised, unless
/// it asks to re-resolve the recorded scope.
/// </summary>
internal sealed class RunCloneService(TcmsDbContext db, ProjectScope scope, RunCreateService creates)
{
    public async Task<RunWrite> CloneAsync(
        Guid userId,
        Guid projectId,
        Guid runId,
        RunCloneBody request,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await db.LiveRuns(projectId).AsNoTracking().SingleOrDefaultAsync(run => run.Id == runId, cancellationToken)
                is not { } source)
        {
            return new RunWrite.NotFound();
        }

        var recorded = RunScopeDocument.Read(source.ScopeRequest);
        if (request.Rescope != true)
        {
            var copied = await CopiedAsync(source, request, cancellationToken);
            return await creates.CreateAsync(userId, projectId, copied, idempotencyKey, source, cancellationToken);
        }

        // Refused, not downgraded to a plain clone: the two cover different cases and look alike afterwards.
        if (recorded is null)
        {
            return new RunWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["rescope"] =
                [
                    "This run has no recorded scope to re-resolve — it was created before the request was stored, or by an "
                    + "ingested report. Clone it as it is, or create a new run from the suites and tags you want.",
                ],
            });
        }

        var rescoped = Derived(source, request) with
        {
            PlanId = recorded.PlanId,
            CaseIds = [.. recorded.CaseIds],
            SuiteIds = [.. recorded.SuiteIds],
            Tags = [.. recorded.Tags],
        };
        return await creates.CreateAsync(userId, projectId, rescoped, idempotencyKey, source, cancellationToken);
    }

    /// <summary>The resolved case list is the whole scope: passing an arm as well would widen the clone past its source.</summary>
    private async Task<RunWriteBody> CopiedAsync(TestRunRow source, RunCloneBody request, CancellationToken cancellationToken)
    {
        var caseIds = await db.Set<TestExecutionRow>()
            .Where(execution => execution.ProjectId == source.ProjectId && execution.RunId == source.Id)
            .OrderBy(execution => execution.CaseId)
            .Select(execution => (Guid?)execution.CaseId)
            .ToListAsync(cancellationToken);
        return Derived(source, request) with { CaseIds = caseIds };
    }

    /// <summary>
    /// The source's request without its scope. The commit and branch are not inherited: they name the code that ran, and a fresh
    /// clone has run nothing.
    /// </summary>
    private static RunWriteBody Derived(TestRunRow source, RunCloneBody request) =>
        new(
            request.Name,
            source.PlanId,
            request.ConfigurationId ?? source.ConfigurationId,
            request.ReleaseVersion ?? source.ReleaseVersion,
            ReleaseStack: null,
            request.BuildNumber ?? source.BuildNumber,
            CommitSha: null,
            Branch: null,
            CaseIds: [],
            SuiteIds: [],
            Tags: [],
            request.AssigneeId,
            request.OverrideApprovalGate);
}
