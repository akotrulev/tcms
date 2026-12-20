namespace Tcms.Project;

/// <summary>
/// A new project's first Manager (plan 034), as <c>Tcms.Identity</c> knows people and grants. Declared here because
/// <c>Tcms.Project</c> never references <c>Tcms.Identity</c> (a cycle). Both questions are asked in the scope's company.
/// </summary>
public interface IProjectManagers
{
    /// <summary>Whether <paramref name="userId"/> is an <c>ACTIVE</c> or <c>INVITED</c> member of this company.</summary>
    Task<bool> MayBeFirstManagerAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Grants Manager on a project this request has just created, inside the caller's transaction, so no project is ever
    /// committed without one.
    /// </summary>
    Task GrantFirstManagerAsync(Guid projectId, Guid userId, Guid grantedBy, CancellationToken cancellationToken);
}
