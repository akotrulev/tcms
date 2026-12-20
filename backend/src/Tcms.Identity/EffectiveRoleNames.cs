namespace Tcms.Identity;

/// <summary>
/// Which one role name a person acts under on a project — the Java <c>EffectiveRoleNames</c>. A grant naming the
/// project replaces the inherited company-wide role (roles spec §A1.1); of several grants on one project, or several
/// inherited ones, the role carrying more permissions wins, ties broken by name, so the answer is stable between
/// requests whatever order the rows came in.
/// </summary>
internal sealed class EffectiveRoleNames
{
    private static readonly IComparer<ProjectRoleName> NamedByStrength = Comparer<ProjectRoleName>.Create(
        (left, right) => left.PermissionCount != right.PermissionCount
            ? left.PermissionCount.CompareTo(right.PermissionCount)
            : string.CompareOrdinal(left.RoleName, right.RoleName));

    private static readonly IComparer<InheritedRoleName> InheritedByStrength = Comparer<InheritedRoleName>.Create(
        (left, right) => left.PermissionCount != right.PermissionCount
            ? left.PermissionCount.CompareTo(right.PermissionCount)
            : string.CompareOrdinal(left.RoleName, right.RoleName));

    private readonly Dictionary<(Guid UserId, Guid ProjectId), ProjectRoleName> named;
    private readonly Dictionary<Guid, string> inherited;

    private EffectiveRoleNames(
        Dictionary<(Guid UserId, Guid ProjectId), ProjectRoleName> named, Dictionary<Guid, string> inherited)
    {
        this.named = named;
        this.inherited = inherited;
    }

    public static EffectiveRoleNames Of(
        IEnumerable<ProjectRoleName> namedGrants, IEnumerable<InheritedRoleName> inheritedGrants)
    {
        ArgumentNullException.ThrowIfNull(namedGrants);
        ArgumentNullException.ThrowIfNull(inheritedGrants);

        var named = new Dictionary<(Guid UserId, Guid ProjectId), ProjectRoleName>();
        foreach (var row in namedGrants)
        {
            var key = (row.UserId, row.ProjectId);
            named[key] = named.TryGetValue(key, out var existing) && NamedByStrength.Compare(row, existing) <= 0
                ? existing
                : row;
        }

        var strongestInherited = new Dictionary<Guid, InheritedRoleName>();
        foreach (var row in inheritedGrants)
        {
            strongestInherited[row.UserId] =
                strongestInherited.TryGetValue(row.UserId, out var existing) && InheritedByStrength.Compare(row, existing) <= 0
                    ? existing
                    : row;
        }

        return new EffectiveRoleNames(
            named, strongestInherited.ToDictionary(entry => entry.Key, entry => entry.Value.RoleName));
    }

    /// <summary>The name on one project: the winning named grant's, else the inherited role's, else null — never a placeholder.</summary>
    public string? On(Guid userId, Guid projectId) =>
        named.TryGetValue((userId, projectId), out var winner) ? winner.RoleName : inherited.GetValueOrDefault(userId);

    /// <summary>The grant that won on the project, so <c>via</c> is read from it and not from a second ranking.</summary>
    public ProjectRoleName? NamedGrantOn(Guid userId, Guid projectId) => named.GetValueOrDefault((userId, projectId));

    /// <summary>The names on <paramref name="projectIds"/>; a project with none is absent, and nothing else is added.</summary>
    public IReadOnlyDictionary<Guid, string> ForPerson(Guid userId, IEnumerable<Guid> projectIds)
    {
        ArgumentNullException.ThrowIfNull(projectIds);
        var names = new Dictionary<Guid, string>();
        foreach (var projectId in projectIds)
        {
            if (On(userId, projectId) is { } name)
            {
                names[projectId] = name;
            }
        }

        return names;
    }
}
