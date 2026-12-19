namespace Tcms.Repository.Cases;

/// <summary>A case's lifecycle moves. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface ICaseStatusService
{
    Task<CaseWrite> SetStatusAsync(
        Guid userId, Guid projectId, Guid caseId, CaseStatusBody? request, CancellationToken cancellationToken);
}
