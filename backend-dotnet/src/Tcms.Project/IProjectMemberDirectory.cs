using Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>
/// Who works on a project — the Java <c>ProjectMemberDirectory</c>, implemented by <c>Tcms.Identity</c>: the ACTIVE
/// members of the scope's company who can view it, by display name without case.
/// </summary>
public interface IProjectMemberDirectory
{
    Task<IReadOnlyList<UserRef>> MembersOfAsync(Guid projectId, CancellationToken cancellationToken);
}
