using Tcms.Identity.Persistence;

namespace Tcms.Identity;

/// <summary>Company and project role grants in the scope's company — the Java <c>RoleAssignmentRepository</c>.</summary>
public interface IRoleAssignmentRepository
{
    Task<IReadOnlyList<RoleAssignment>> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Deletes grant <paramref name="assignmentId"/> and flushes, inside the scope's unit of work.</summary>
    Task DeleteAsync(Guid assignmentId, CancellationToken cancellationToken);
}
