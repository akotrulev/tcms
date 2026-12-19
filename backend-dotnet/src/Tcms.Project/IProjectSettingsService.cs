namespace Tcms.Project;

/// <summary>A project's policy settings. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IProjectSettingsService
{
    Task<SettingsWrite> UpdateAsync(Guid userId, Guid projectId, ProjectSettingsBody? body, CancellationToken cancellationToken);
}
