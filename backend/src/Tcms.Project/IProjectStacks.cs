namespace Tcms.Project;

/// <summary>
/// The stacks of a project, asked by the modules that may not see <c>tracker</c>'s rows (plan 036): declared here and implemented
/// by <c>Tcms.Tracker</c>. Asked in the scope's company, so another company's stack is absent, never an error. It resolves and does
/// not authorize.
/// </summary>
public interface IProjectStacks
{
    /// <summary>Whether <paramref name="stackId"/> is an active (not archived) stack of <paramref name="projectId"/>.</summary>
    Task<bool> IsActiveInProjectAsync(Guid projectId, Guid stackId, CancellationToken cancellationToken);
}
