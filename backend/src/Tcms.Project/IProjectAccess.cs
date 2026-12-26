namespace Tcms.Project;

/// <summary>
/// What a caller may do on a project, asked by the modules that own the rows — the Java <c>ProjectAccess</c>. Declared
/// here and implemented by <c>Tcms.Identity</c>, because <c>Tcms.Project</c> never references <c>Tcms.Identity</c> (a
/// cycle). Every question is asked in the scope's company; code asks permissions, never role names.
/// </summary>
public interface IProjectAccess
{
    /// <summary>The key that makes a project visible.</summary>
    const string ViewProject = "project:read";

    /// <summary>Whether <paramref name="userId"/> holds <c>project:read</c> on <paramref name="projectId"/>.</summary>
    Task<bool> CanViewAsync(Guid userId, Guid projectId, CancellationToken cancellationToken);

    /// <summary>Whether <paramref name="userId"/> holds <paramref name="permission"/> on <paramref name="projectId"/>.</summary>
    /// <exception cref="ArgumentException">The key is not in the catalogue.</exception>
    Task<bool> CanDoAsync(Guid userId, Guid projectId, string permission, CancellationToken cancellationToken);

    /// <summary>
    /// Those of <paramref name="projectIds"/> <paramref name="userId"/> holds <paramref name="permission"/> on — what
    /// <see cref="CanDoAsync"/> answers for each, at a cost that does not grow with their number. A list of projects is
    /// asked here, never one call a project.
    /// </summary>
    /// <exception cref="ArgumentException">The key is not in the catalogue.</exception>
    Task<IReadOnlySet<Guid>> ProjectsWhereCanDoAsync(
        Guid userId, IReadOnlyCollection<Guid> projectIds, string permission, CancellationToken cancellationToken);

    /// <summary>
    /// Those of <paramref name="userIds"/> who hold <paramref name="permission"/> on <paramref name="projectId"/>, at a cost
    /// that does not grow with their number.
    /// </summary>
    /// <exception cref="ArgumentException">The key is not in the catalogue.</exception>
    Task<IReadOnlySet<Guid>> UsersWhoCanDoAsync(
        IReadOnlyCollection<Guid> userIds, Guid projectId, string permission, CancellationToken cancellationToken);

    /// <summary>
    /// Whether <paramref name="userId"/> may act with <paramref name="permission"/> on a row <paramref name="authorId"/>
    /// wrote: <c>ALL</c> always, <c>OWN</c> only their own.
    /// </summary>
    /// <exception cref="InvalidOperationException">The permission is <c>PLAN_SCOPE</c>-qualified for this caller:
    /// authorship does not decide it, <see cref="CanDoOnScopeAsync"/> does.</exception>
    Task<bool> CanDoOnAuthoredAsync(
        Guid userId, Guid projectId, string permission, Guid? authorId, CancellationToken cancellationToken);

    /// <summary>
    /// Whether <paramref name="userId"/> may act with <paramref name="permission"/> on a row:
    /// <c>ALL</c> always, <c>PLAN_SCOPE</c> only a plan-scoped row.
    /// </summary>
    /// <exception cref="InvalidOperationException">The permission is <c>OWN</c>-qualified for this caller: row scope
    /// does not decide it, <see cref="CanDoOnAuthoredAsync"/> does.</exception>
    Task<bool> CanDoOnScopeAsync(
        Guid userId, Guid projectId, string permission, bool rowIsPlanScoped, CancellationToken cancellationToken);

    /// <summary>Whether <paramref name="userId"/> holds <paramref name="permission"/> company-wide (the SYSTEM and COMPANY terms).</summary>
    Task<bool> CanDoInCompanyAsync(Guid userId, string permission, CancellationToken cancellationToken);

    /// <summary>
    /// The role name <paramref name="userId"/> acts under on each of <paramref name="projectIds"/> — a grant naming the
    /// project, else the inherited company-wide project role (roles spec §A1.1). A project with no name is absent, never null.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> EffectiveProjectRoleNamesAsync(
        Guid userId, IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken);
}
