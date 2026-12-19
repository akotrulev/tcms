namespace Tcms.Execution.Attachments;

/// <summary>Attaching evidence to an execution. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IEvidenceService
{
    Task<EvidenceWrite> AttachAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, EvidenceUpload upload, CancellationToken cancellationToken);
}
