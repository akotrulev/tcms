using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Execution.Runs;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using CaseStatusView = Tcms.Http.Contract.CaseStatus;
using ExecutionView = Tcms.Http.Contract.TestExecution;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.Executions;

/// <summary>
/// Reading one execution and recording its verdict — the Java <c>ExecutionService</c>. The gates in order: reach (404),
/// by whether a verdict stands either <c>project:contribute</c> (changing one) or <c>result:submit</c> and then <c>project:contribute</c>
/// (recording the first), the closed run and the version. The verdict, the run's start, the audit rows and the notice that results moved are one transaction.
/// </summary>
internal sealed class ExecutionService(
    TcmsDbContext db,
    ProjectScope scope,
    ExecutionTargets targets,
    ResultStatuses statuses,
    ExecutionViews views,
    ICaseFacts cases,
    IOutbox outbox,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IExecutionService
{
    private const string SubmitResult = "result:submit";
    private const string Contribute = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<ExecutionView?> FindAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, CancellationToken cancellationToken) =>
        await targets.ResolveAsync(userId, projectId, runId, executionId, cancellationToken) is { } target
            ? await views.DetailAsync(
                CompanyId, target.Execution, await statuses.ByIdAsync(projectId, cancellationToken), cancellationToken)
            : null;

    /// <param name="expectedVersion">The <c>If-Match</c> sent, or null for last-write-wins.</param>
    public async Task<ExecutionWrite> RecordAsync(
        Guid userId,
        Guid projectId,
        Guid runId,
        Guid executionId,
        ExecutionResultBody body,
        long? expectedVersion,
        CancellationToken cancellationToken)
    {
        using var activity = ExecutionTelemetry.Source.StartActivity(ExecutionTelemetry.ResultRecordSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await GateAsync(userId, projectId, runId, executionId, body, expectedVersion, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (DbUpdateConcurrencyException)
        {
            var stale = new ExecutionWrite.Stale();
            activity?.SetTag(TelemetryAttributes.Outcome, stale.Name);
            return stale;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<ExecutionWrite> GateAsync(
        Guid userId,
        Guid projectId,
        Guid runId,
        Guid executionId,
        ExecutionResultBody body,
        long? expectedVersion,
        CancellationToken cancellationToken)
    {
        if (await targets.ResolveAsync(userId, projectId, runId, executionId, cancellationToken) is not { } target)
        {
            return new ExecutionWrite.NotFound();
        }

        var amending = target.Execution.StatusId is not null;
        var gate = await scope.WriteGateAsync(userId, projectId, amending ? Contribute : SubmitResult, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return gate == ProjectScope.Gate.Denied ? new ExecutionWrite.Forbidden(amending) : new ExecutionWrite.NotFound();
        }

        if (!amending && !await scope.HoldsAsync(userId, projectId, Contribute, cancellationToken))
        {
            return new ExecutionWrite.NotExecuting();
        }

        if (RunLifecycle.IsClosed(target.Run.Status))
        {
            return new ExecutionWrite.RunClosed();
        }

        return expectedVersion is { } expected && expected != target.Execution.LockVersion
            ? new ExecutionWrite.Stale()
            : await ApplyAsync(userId, target, body, cancellationToken);
    }

    private async Task<ExecutionWrite> ApplyAsync(
        Guid userId, ExecutionTarget target, ExecutionResultBody body, CancellationToken cancellationToken)
    {
        var (run, execution) = target;
        var vocabulary = await statuses.ByIdAsync(execution.ProjectId, cancellationToken);
        var pin = (await cases.PinnedCasesAsync([execution.CaseVersionId], cancellationToken))
            .GetValueOrDefault(execution.CaseVersionId);
        var errors = ResultRules.Validate(
            body,
            vocabulary.Keys.ToHashSet(),
            (pin?.Steps ?? []).Select(step => step.StepId).OfType<Guid>().ToHashSet());
        if (!errors.IsEmpty)
        {
            return new ExecutionWrite.Invalid(errors.ToDictionary());
        }

        var statusId = body.StatusId.GetValueOrDefault();
        var previous = execution.StatusId is { } standing ? vocabulary.GetValueOrDefault(standing) : null;
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Saved before anything else: the version check is what a second writer of this row must hit first.
        execution.Record(statusId, userId, token.Token?.TokenId, body.Comment, body.DurationMs, now);
        await db.SaveChangesAsync(cancellationToken);
        await RecordStepsAsync(execution, body.StepResults, cancellationToken);
        await StartRunAsync(run, userId, now, cancellationToken);
        AuditVerdict(userId, execution, pin, previous, vocabulary[statusId], now);
        await outbox.RecordCoalescedAsync(OutboxEvents.ResultsChanged, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // Read back, so that the response carries what was stored: the bumped version and the column's own precision.
        var stored = await db.Set<TestExecutionRow>().AsNoTracking()
            .SingleAsync(row => row.Id == execution.Id, cancellationToken);
        var view = await views.DetailAsync(CompanyId, stored, vocabulary, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        ExecutionTelemetry.ResultsRecorded.Add(1, new TagList { { "source", "manual" } });
        return new ExecutionWrite.Updated(view);
    }

    /// <summary>A step named twice is one row holding the last verdict sent; a step not named keeps the one it has.</summary>
    private async Task RecordStepsAsync(
        TestExecutionRow execution, IReadOnlyList<StepResultBody?>? sent, CancellationToken cancellationToken)
    {
        if (sent is not { Count: > 0 })
        {
            return;
        }

        var byStep = await db.Set<StepOutcome>()
            .Where(outcome => outcome.ExecutionId == execution.Id)
            .ToDictionaryAsync(outcome => outcome.StepId, cancellationToken);
        foreach (var step in sent.OfType<StepResultBody>())
        {
            var stepId = step.StepId.GetValueOrDefault();
            if (byStep.TryGetValue(stepId, out var outcome))
            {
                outcome.Amend(step.StatusId, step.Comment);
            }
            else
            {
                byStep[stepId] = StepOutcome.Record(
                    ids.NewId(), execution.CompanyId, execution.Id, stepId, step.StatusId, step.Comment);
                db.Add(byStep[stepId]);
            }
        }
    }

    /// <summary>The first verdict starts the run; the conditional update decides which request that was.</summary>
    private async Task StartRunAsync(TestRunRow run, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await db.StartIfNotStartedAsync(run.ProjectId, run.Id, userId, now, cancellationToken) == 1)
        {
            db.Add(AuditEventEntity.Record(
                ids.NewId(), run.CompanyId, run.ProjectId, userId, token.Token?.TokenId, "run.started", "test_run", [run.Id],
                new JsonObject { ["run"] = run.Key }.ToJsonString(), now));
        }
    }

    private void AuditVerdict(
        Guid userId,
        TestExecutionRow execution,
        PinnedCase? pin,
        CaseStatusView? previous,
        CaseStatusView recorded,
        DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(), execution.CompanyId, execution.ProjectId, userId, token.Token?.TokenId,
            previous is null ? "execution.recorded" : "execution.amended", AssignmentAudit.TargetType, [execution.Id],
            new JsonObject { ["case"] = pin?.CaseKey ?? string.Empty, ["from"] = previous?.Name, ["to"] = recorded.Name }
                .ToJsonString(),
            now));
}
