using Tcms.Identity.Persistence;

namespace Tcms.Identity;

/// <summary>Company and project role grants in the scope's company — the Java <c>RoleAssignmentRepository</c>.</summary>
public interface IRoleAssignmentRepository
{
    Task<IReadOnlyList<RoleAssignment>> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Every project-role grant reaching <paramref name="userIds"/> in <paramref name="companyId"/>: those naming a project, and the
    /// company-wide ones. It says how people are staffed, never what they may do. The caller applies the override of roles spec
    /// §A1.1 itself (a grant naming the project replaces the company-wide ones there), because pricing keeps every role that survives
    /// it and not the strongest one.
    /// </summary>
    Task<IReadOnlyList<HeldProjectRole>> ProjectRolesHeldByAsync(
        Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>Deletes grant <paramref name="assignmentId"/> and flushes, inside the scope's unit of work.</summary>
    Task DeleteAsync(Guid assignmentId, CancellationToken cancellationToken);
}
