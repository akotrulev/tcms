namespace Tcms.Crm;

/// <summary>The client a project is for. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IProjectClientService
{
    Task<CrmOutcome<Tcms.Http.Contract.Project>> AttachAsync(Guid userId, Guid projectId, Guid? clientId, CancellationToken cancellationToken);
}
