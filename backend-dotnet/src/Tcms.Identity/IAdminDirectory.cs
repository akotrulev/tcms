namespace Tcms.Identity;

/// <summary>The admin surface's reach question — the Java <c>AdminDirectoryService.reachOf</c>.</summary>
public interface IAdminDirectory
{
    /// <summary>
    /// <paramref name="userId"/>'s reach in the scope's company: <c>company:read</c> asked at COMPANY scope (never
    /// "held on any project"), and the projects they hold <c>project:read</c> on.
    /// </summary>
    Task<AdminReach> ReachOfAsync(Guid userId, CancellationToken cancellationToken);
}
