using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using EvidenceRow = Tcms.Execution.Persistence.Evidence;
using EvidenceView = Tcms.Http.Contract.Evidence;

namespace Tcms.Execution.Attachments;

/// <summary>Evidence rows as the API serves them — the Java <c>EvidenceViews</c>. The one place the content url is built.</summary>
internal sealed class EvidenceViews(TcmsDbContext db, ExecutionPeople people)
{
    /// <summary>One execution's evidence, oldest first, split between the execution as a whole and its step results.</summary>
    public async Task<PartitionedEvidence> OfExecutionAsync(
        Guid companyId, Guid projectId, Guid runId, Guid executionId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<EvidenceRow>().AsNoTracking()
            .Where(row => row.ExecutionId == executionId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var views = await RenderAsync(companyId, projectId, runId, rows, cancellationToken);
        return new PartitionedEvidence(
            [.. views.Where(entry => entry.StepResultId is null).Select(entry => entry.View)],
            views.Where(entry => entry.StepResultId is not null)
                .ToLookup(entry => entry.StepResultId.GetValueOrDefault(), entry => entry.View));
    }

    /// <summary>A row whose attachment cannot be read is skipped: an entry with no name and no working link helps nobody.</summary>
    public async Task<IReadOnlyList<(Guid? StepResultId, EvidenceView View)>> RenderAsync(
        Guid companyId, Guid projectId, Guid runId, IReadOnlyList<EvidenceRow> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] attachmentIds = [.. rows.Select(row => row.AttachmentId).Distinct()];
        var files = await db.Set<AttachmentRow>().AsNoTracking()
            .Where(file => attachmentIds.Contains(file.Id))
            .ToDictionaryAsync(file => file.Id, cancellationToken);
        var authors = await people.ResolveAsync(
            companyId, [.. rows.Select(row => row.CreatedBy).OfType<Guid>().Distinct()], cancellationToken);

        return
        [
            .. rows.Where(row => files.ContainsKey(row.AttachmentId))
                .Select(row =>
                {
                    var file = files[row.AttachmentId];
                    return (row.StepResultId, new EvidenceView(
                        row.Caption,
                        file.ContentType,
                        Instant.Of(row.CreatedAt).GetValueOrDefault(),
                        authors[row.CreatedBy],
                        file.Filename,
                        row.Id,
                        checked((int)file.SizeBytes),
                        thumbnailUrl: null,
                        $"/api/v1/projects/{projectId:D}/runs/{runId:D}/executions/{row.ExecutionId:D}/evidence/{row.Id:D}/content"));
                }),
        ];
    }
}

/// <summary>One execution's evidence: what is on the execution, and what is on each step result.</summary>
internal sealed record PartitionedEvidence(
    IReadOnlyList<EvidenceView> OnExecution, ILookup<Guid, EvidenceView> ByStepResult);
