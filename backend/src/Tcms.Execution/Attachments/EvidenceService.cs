using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Executions;
using Tcms.Execution.Persistence;
using Tcms.Execution.Runs;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using EvidenceRow = Tcms.Execution.Persistence.Evidence;

namespace Tcms.Execution.Attachments;

/// <summary>
/// Attaching, serving and removing the proof behind a result — the Java <c>EvidenceService</c>. Attach needs
/// <c>result:submit</c>; delete needs <c>project:contribute</c>, asked with the row's author for the <c>OWN</c> mechanism, which no grant uses; download
/// needs only the project read gate. A closed run freezes both writes.
/// </summary>
/// <remarks>
/// A filesystem does not roll back, so the order is chosen to leave the recoverable half behind: an upload is staged,
/// its rows written and the bytes moved under their key inside one transaction, and a removal deletes the rows before
/// the bytes. What a failure can leave is a file no row names after a commit that failed, or a row whose file is missing
/// after a delete whose commit failed.
/// </remarks>
internal sealed class EvidenceService(
    TcmsDbContext db,
    ProjectScope scope,
    ExecutionTargets targets,
    EvidenceViews views,
    IAttachmentStore store,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : IEvidenceService
{
    private const string SubmitResult = "result:submit";
    private const string Contribute = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<EvidenceWrite> AttachAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, EvidenceUpload upload, CancellationToken cancellationToken)
    {
        using var activity = ExecutionTelemetry.Source.StartActivity(ExecutionTelemetry.EvidenceAttachSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await GateAttachAsync(userId, projectId, runId, executionId, upload, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            if (outcome is EvidenceWrite.Attached)
            {
                ExecutionTelemetry.EvidenceSize.Record(upload.File.SizeBytes);
            }

            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    public async Task<EvidenceWrite> DeleteAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, Guid evidenceId, CancellationToken cancellationToken)
    {
        if (await targets.ResolveAsync(userId, projectId, runId, executionId, cancellationToken) is not { } target)
        {
            return new EvidenceWrite.NotFound();
        }

        return await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await RemoveAsync(userId, target, evidenceId, cancellationToken),
            ProjectScope.Gate.Denied => new EvidenceWrite.Forbidden(),
            _ => new EvidenceWrite.NotFound(),
        };
    }

    /// <summary>
    /// The bytes, for anybody who may read the execution, outside any transaction: a download must not hold a
    /// connection. Null when the row exists and its file does not — 404 is the honest answer there.
    /// </summary>
    public async Task<EvidenceDownload?> OpenAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, Guid evidenceId, CancellationToken cancellationToken)
    {
        if (await targets.ResolveAsync(userId, projectId, runId, executionId, cancellationToken) is not { } target
            || await RowAsync(target, evidenceId, cancellationToken) is not { } evidence
            || await db.Set<AttachmentRow>().AsNoTracking()
                .SingleOrDefaultAsync(file => file.Id == evidence.AttachmentId, cancellationToken) is not { } attachment)
        {
            return null;
        }

        return store.Open(attachment.StorageKey) is { } blob
            ? new EvidenceDownload(attachment.Filename, attachment.ContentType, blob)
            : null;
    }

    /// <summary>Scoped by execution as well as by id: the id alone would serve a row through another execution's path.</summary>
    private Task<EvidenceRow?> RowAsync(ExecutionTarget target, Guid evidenceId, CancellationToken cancellationToken) =>
        db.Set<EvidenceRow>().SingleOrDefaultAsync(
            row => row.Id == evidenceId && row.ExecutionId == target.Execution.Id, cancellationToken);

    private async Task<EvidenceWrite> GateAttachAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, EvidenceUpload upload, CancellationToken cancellationToken)
    {
        // Reach first, so an unreachable target is a bodiless 404 before any permission is consulted.
        if (await targets.ResolveAsync(userId, projectId, runId, executionId, cancellationToken) is not { } target)
        {
            return new EvidenceWrite.NotFound();
        }

        return await scope.WriteGateAsync(userId, projectId, SubmitResult, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await WriteAsync(userId, target, upload, cancellationToken),
            ProjectScope.Gate.Denied => new EvidenceWrite.Forbidden(),
            _ => new EvidenceWrite.NotFound(),
        };
    }

    private async Task<EvidenceWrite> WriteAsync(
        Guid userId, ExecutionTarget target, EvidenceUpload upload, CancellationToken cancellationToken)
    {
        var (run, execution) = target;

        // Before the step lookup and before the bytes are touched.
        if (RunLifecycle.IsClosed(run.Status))
        {
            return new EvidenceWrite.RunClosed();
        }

        Guid? stepResultId = null;
        if (upload.StepId is { } stepId)
        {
            // Inside the gate, so a caller who may not attach cannot learn which steps have been marked. A step of
            // another case and an unmarked one are one answer; inventing a step_result would record a verdict.
            stepResultId = await db.Set<StepOutcome>()
                .Where(outcome => outcome.ExecutionId == execution.Id && outcome.StepId == stepId)
                .Select(outcome => (Guid?)outcome.Id)
                .SingleOrDefaultAsync(cancellationToken);
            if (stepResultId is null)
            {
                return new EvidenceWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["stepId"] = ["Record a result for this step before attaching evidence to it."],
                });
            }
        }

        var now = time.GetUtcNow();
        var key = BlobUpload.Key(CompanyId, execution.Id, ids);
        using var staged = await store.PutStreamAsync(key, upload.File.Content, cancellationToken);
        // The attachment's owner is the step result when there is one, so owner_type says what the file documents.
        var file = stepResultId is { } step
            ? AttachmentRow.ForStepResult(
                ids.NewId(), CompanyId, execution.ProjectId, step, key, upload.File, staged.Written, userId, now)
            : AttachmentRow.ForExecution(
                ids.NewId(), CompanyId, execution.ProjectId, execution.Id, key, upload.File, staged.Written, userId, now);
        var evidence = EvidenceRow.Attach(
            ids.NewId(), CompanyId, execution.Id, stepResultId, file.Id, upload.Caption, userId, now);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Two saves: evidence references attachment in the database and not in the model, so EF would not order them.
        db.Add(file);
        await db.SaveChangesAsync(cancellationToken);
        db.Add(evidence);
        await db.SaveChangesAsync(cancellationToken);
        staged.Publish();

        var view = (await views.RenderAsync(CompanyId, execution.ProjectId, run.Id, [evidence], cancellationToken))[0].View;
        await transaction.CommitAsync(cancellationToken);
        return new EvidenceWrite.Attached(view);
    }

    private async Task<EvidenceWrite> RemoveAsync(
        Guid userId, ExecutionTarget target, Guid evidenceId, CancellationToken cancellationToken)
    {
        if (await RowAsync(target, evidenceId, cancellationToken) is not { } evidence)
        {
            return new EvidenceWrite.NotFound();
        }

        // Before authorship: a closed run refuses everybody, the person who attached the file included.
        if (RunLifecycle.IsClosed(target.Run.Status))
        {
            return new EvidenceWrite.RunClosed();
        }

        // After the lookup, because the answer depends on the row. A row with no author is not the caller's own.
        if (!await scope.HoldsOnAuthoredAsync(
                userId, target.Run.ProjectId, Contribute, evidence.CreatedBy, cancellationToken))
        {
            return new EvidenceWrite.NotTheAuthor();
        }

        var file = await db.Set<AttachmentRow>()
            .SingleOrDefaultAsync(row => row.Id == evidence.AttachmentId, cancellationToken);

        // Hard delete: a screenshot removed on request has to leave the disk. The referencing row goes first.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Remove(evidence);
        await db.SaveChangesAsync(cancellationToken);
        if (file is not null)
        {
            db.Remove(file);
            await db.SaveChangesAsync(cancellationToken);
            store.Delete(file.StorageKey);
        }

        await transaction.CommitAsync(cancellationToken);
        return new EvidenceWrite.Deleted();
    }
}
