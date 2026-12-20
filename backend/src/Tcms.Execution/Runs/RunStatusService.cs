using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.Runs;

/// <summary>
/// Completing, aborting and reopening a run — the Java <c>RunStatusService</c>, gate <c>project:contribute</c>. No <c>If-Match</c>: the
/// request names an absolute target. The row, its audit row and a completion's notice are one save.
/// </summary>
internal sealed class RunStatusService(
    TcmsDbContext db,
    ProjectScope scope,
    RunService views,
    IOutbox outbox,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IRunStatusService
{
    private const string Contribute = "project:contribute";

    public async Task<RunWrite> SetStatusAsync(
        Guid userId, Guid projectId, Guid runId, RunStatusBody request, CancellationToken cancellationToken)
    {
        using var activity = ExecutionTelemetry.Source.StartActivity(ExecutionTelemetry.RunStatusSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken) switch
            {
                ProjectScope.Gate.Allowed => await ApplyAsync(userId, projectId, runId, request, cancellationToken),
                ProjectScope.Gate.Denied => new RunWrite.Forbidden(),
                _ => new RunWrite.NotFound(),
            };
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<RunWrite> ApplyAsync(
        Guid userId, Guid projectId, Guid runId, RunStatusBody request, CancellationToken cancellationToken)
    {
        if (RunLifecycle.Parse(request.Status) is not { } requested)
        {
            return new RunWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["status"] = ["Choose a status: NOT_STARTED, IN_PROGRESS, COMPLETED or ABORTED."],
            });
        }

        if (await db.LiveRuns(projectId).SingleOrDefaultAsync(run => run.Id == runId, cancellationToken) is not { } found)
        {
            return new RunWrite.NotFound();
        }

        return RunLifecycle.Decide(found.Status, requested, found.StartedAt is not null) switch
        {
            RunLifecycle.Decision.Refused refused => new RunWrite.Refused(refused.Message),
            RunLifecycle.Decision.Unchanged => new RunWrite.Updated(await views.ViewOfAsync(found, cancellationToken)),
            RunLifecycle.Decision.Move move => await MoveAsync(userId, found, move.Target, cancellationToken),
            _ => throw new InvalidOperationException("Unmapped ladder decision."),
        };
    }

    private async Task<RunWrite> MoveAsync(Guid userId, TestRunRow run, string target, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var previous = run.Status;
        run.ApplyStatus(target, userId, now);
        db.Add(AuditEventEntity.Record(
            ids.NewId(), run.CompanyId, run.ProjectId, userId, token.Token?.TokenId, RunLifecycle.ActionFor(target), "test_run",
            [run.Id], new JsonObject { ["run"] = run.Key, ["from"] = previous, ["to"] = target }.ToJsonString(), now));
        var view = await views.ViewOfAsync(run, cancellationToken);
        // Completion only: aborting is not completing, and a reopen is not an ending.
        if (target == RunStatus.Completed)
        {
            outbox.Record(
                RunCompletedEvent.Aggregate, run.Id, OutboxEvents.RunCompleted,
                RunCompletedEvent.Of(ids.NewId(), run.ProjectId, view));
        }

        await db.SaveChangesAsync(cancellationToken);
        if (RunLifecycle.IsClosed(target))
        {
            ExecutionTelemetry.RunsClosed.Add(1, new TagList { { "status", target == RunStatus.Completed ? "completed" : "aborted" } });
        }

        return new RunWrite.Updated(view);
    }
}
