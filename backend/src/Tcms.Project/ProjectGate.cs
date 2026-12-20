using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Project;

/// <summary>
/// <strong>The one implementation of "may this caller see this project"</strong> — the gates of the Java
/// <c>ProjectService</c>. Access is two independent gates: the company (the named query filter and RLS, set from the session
/// before this runs) and an explicit grant, asked through <see cref="IProjectAccess"/> so the permission evaluator stays the
/// only answer. Company membership conveys zero project visibility.
/// </summary>
/// <remarks>
/// Visibility is decided before any permission, so a caller who cannot see a project cannot tell an absent id from an
/// ungranted one by a 403. Permissions are constants at the call site, never a value the request names.
/// </remarks>
internal sealed class ProjectGate(TcmsDbContext db, IProjectAccess access)
{
    /// <summary>The project, read-only, when the caller may see it; null for all three unreachable reasons alike.</summary>
    public async Task<ProjectEntity?> VisibleAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<ProjectEntity>().AsNoTracking().FirstOrDefaultAsync(project => project.Id == projectId, cancellationToken)
            is { } project && await access.CanViewAsync(userId, project.Id, cancellationToken)
            ? project
            : null;

    /// <summary>Every project of the active company the caller may see, by name — possibly none.</summary>
    public async Task<IReadOnlyList<ProjectEntity>> AllVisibleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var candidates = await db.Set<ProjectEntity>().AsNoTracking()
            .OrderBy(project => project.Name).ThenBy(project => project.Id)
            .ToListAsync(cancellationToken);
        var visible = new List<ProjectEntity>(candidates.Count);
        foreach (var project in candidates)
        {
            if (await access.CanViewAsync(userId, project.Id, cancellationToken))
            {
                visible.Add(project);
            }
        }

        return visible;
    }

    /// <summary>
    /// A read that costs a key beyond visibility (the Java <c>readGranted</c>): unreachable is 404, a visible project without
    /// <paramref name="permission"/> is 403.
    /// </summary>
    public async Task<GateResult> ReadGrantedAsync(
        Guid userId, Guid projectId, string permission, CancellationToken cancellationToken) =>
        await VisibleAsync(userId, projectId, cancellationToken) is not { } project
            ? new GateResult.Unreachable()
            : await Granted(userId, project, permission, cancellationToken);

    /// <summary>
    /// The gate for every project-scoped write (the Java <c>writeGranted</c>). The project comes back tracked, so the write
    /// that follows changes it in place.
    /// </summary>
    public async Task<GateResult> WriteGrantedAsync(
        Guid userId, Guid projectId, string permission, CancellationToken cancellationToken) =>
        await ReachableForWriteAsync(userId, projectId, cancellationToken) is not { } project
            ? new GateResult.Unreachable()
            : await Granted(userId, project, permission, cancellationToken);

    /// <summary>
    /// The read half of a write's gate alone, tracked: for a write whose permission is decided by the row it names (the
    /// Java <c>writeGrantedOnTarget</c>), which resolves its target between this and <see cref="HoldsAsync"/>.
    /// </summary>
    public async Task<ProjectEntity?> ReachableForWriteAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<ProjectEntity>().FirstOrDefaultAsync(project => project.Id == projectId, cancellationToken) is { } project
        && await access.CanViewAsync(userId, project.Id, cancellationToken)
            ? project
            : null;

    /// <summary>Whether the caller holds <paramref name="permission"/> where <paramref name="required"/> says it must be held.</summary>
    public Task<bool> HoldsAsync(Guid userId, Guid projectId, RequiredPermission required, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(required);
        return required.Scope == RequiredPermission.Where.Company
            ? access.CanDoInCompanyAsync(userId, required.Key, cancellationToken)
            : access.CanDoAsync(userId, projectId, required.Key, cancellationToken);
    }

    /// <summary>
    /// The gate for a write that names no project (the Java <c>createGranted</c>): a COMPANY-scope key, held through the
    /// SYSTEM or COMPANY terms. There is nothing to conceal, so the refusal is an honest 403.
    /// </summary>
    public Task<bool> HoldsInCompanyAsync(Guid userId, string permission, CancellationToken cancellationToken) =>
        access.CanDoInCompanyAsync(userId, permission, cancellationToken);

    private async Task<GateResult> Granted(
        Guid userId, ProjectEntity project, string permission, CancellationToken cancellationToken) =>
        await access.CanDoAsync(userId, project.Id, permission, cancellationToken)
            ? new GateResult.Allowed(project)
            : new GateResult.Denied();
}
