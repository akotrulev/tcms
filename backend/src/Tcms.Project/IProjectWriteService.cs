namespace Tcms.Project;

/// <summary>Creating and archiving a project. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IProjectWriteService
{
    Task<ProjectWrite> CreateAsync(Guid userId, ProjectBody body, CancellationToken cancellationToken);

    Task<ProjectWrite> SetArchivedAsync(Guid userId, Guid projectId, ProjectArchiveBody? body, CancellationToken cancellationToken);
}
