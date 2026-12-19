namespace Tcms.Execution.Defects;

/// <summary>Linking a defect to an execution. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IDefectLinkService
{
    Task<DefectLinkWrite> LinkAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, DefectLinkBody body, CancellationToken cancellationToken);
}
