using Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>
/// The repositories a project spans, for a module that hands them on: <c>Tcms.Tracker</c>'s agent task context. The Java
/// <c>ProjectRepoService.forProject</c>.
/// </summary>
/// <remarks>
/// Ungated: the caller has already passed the project read gate, and asking a second permission here would fail an authorized
/// read on reference data. The gated read is <c>GET /projects/{projectId}/repositories</c>.
/// </remarks>
public interface IProjectRepositories
{
    Task<IReadOnlyList<ProjectRepository>> ForProjectAsync(Guid projectId, CancellationToken cancellationToken);
}
