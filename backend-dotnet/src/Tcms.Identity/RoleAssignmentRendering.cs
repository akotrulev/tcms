using Tcms.Http.Contract;
using RoleView = Tcms.Http.Contract.Role;

namespace Tcms.Identity;

/// <summary>
/// What one grant's rendering reads, fetched once per request — the Java <c>AdminDirectoryService.view</c>'s maps. A
/// project's name is on the wire only for a caller who may see it (§6t).
/// </summary>
internal sealed record RoleAssignmentRendering(
    AdminReach Reach,
    IReadOnlyDictionary<Guid, RoleView> Roles,
    IReadOnlyDictionary<Guid, UserRef> People,
    IReadOnlyDictionary<Guid, string> TeamNames,
    IReadOnlyDictionary<Guid, string> ProjectNames)
{
    /// <exception cref="InvalidOperationException">The grant's role is not in the catalogue — the membership baseline, which
    /// no administrable list renders.</exception>
    public RoleAssignment View(Persistence.RoleAssignment grant)
    {
        ArgumentNullException.ThrowIfNull(grant);
        return new RoleAssignment(
            new DateTimeOffset(grant.GrantedAt, TimeSpan.Zero),
            grant.GrantedBy is { } grantedBy ? People.GetValueOrDefault(grantedBy) : null,
            grant.Id,
            grant.ProjectId,
            Reach.MaySee(grant.ProjectId) && grant.ProjectId is { } project ? ProjectNames.GetValueOrDefault(project) : null,
            Roles.TryGetValue(grant.RoleId, out var role)
                ? role
                : throw new InvalidOperationException($"Role {grant.RoleId} is not in the administrable catalogue."),
            grant.TeamId is { } team ? new TeamRef(team, TeamNames.GetValueOrDefault(team, string.Empty)) : null,
            grant.UserId is { } user ? People.GetValueOrDefault(user) : null);
    }
}
