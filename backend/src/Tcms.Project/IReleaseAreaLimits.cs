namespace Tcms.Project;

/// <summary>The project setting a cut splits large areas by (plan 041), for <c>Tcms.Tracker</c>.</summary>
/// <remarks>Ungated: the caller has passed its own gate on <c>projectId</c>.</remarks>
public interface IReleaseAreaLimits
{
    /// <summary>The most issues one part of an area holds, the default for a project with no settings; null when nothing is split.</summary>
    Task<int?> OfAsync(Guid projectId, CancellationToken cancellationToken);
}
