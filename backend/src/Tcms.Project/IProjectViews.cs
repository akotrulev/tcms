using ProjectEntity = Tcms.Project.Persistence.Project;
using ProjectView = Tcms.Http.Contract.Project;

namespace Tcms.Project;

/// <summary>
/// The one <c>Project</c> assembler, for a module that changes a project row it has gated itself — the Java
/// <c>ProjectService#viewOfChanged</c>. A second assembler beside the write would be a second answer to what a project looks like.
/// </summary>
public interface IProjectViews
{
    /// <summary><paramref name="project"/> as <c>GET /projects/{projectId}</c> would render it to <paramref name="userId"/>.</summary>
    Task<ProjectView> ViewOfChangedAsync(ProjectEntity project, Guid userId, CancellationToken cancellationToken);
}
