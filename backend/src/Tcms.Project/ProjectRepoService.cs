using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using RepoEntity = Tcms.Project.Persistence.ProjectRepo;
using RepositoryView = Tcms.Http.Contract.ProjectRepository;

namespace Tcms.Project;

/// <summary>
/// The repositories a project spans — the Java <c>ProjectRepoService</c>. Reading costs <c>project:read</c>, writing
/// <c>project:settings</c>. "Primary" is computed (the lowest position), never stored; a repository of another project is a
/// 404, never an edit.
/// </summary>
internal sealed class ProjectRepoService(
    TcmsDbContext db,
    ProjectGate gate,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids,
    IEnumerable<IProjectStacks> stacks) : IProjectRepositories
{
    public const int MaxName = 200;
    public const int MaxUrl = 500;
    public const int MaxBranch = 200;
    public const int MaxSubdirectory = 500;
    public const int MaxBuildCommand = 1000;
    private const string ProjectRead = "project:read";
    private const string ProjectSettings = "project:settings";

    public Task<IReadOnlyList<RepositoryView>> ForProjectAsync(Guid projectId, CancellationToken cancellationToken) =>
        ViewsAsync(projectId, cancellationToken);

    /// <summary>The repositories in position order: null when the project is unreachable, empty when it spans none.</summary>
    public async Task<ListRead> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await gate.ReadGrantedAsync(userId, projectId, ProjectRead, cancellationToken) switch
        {
            GateResult.Allowed { Project: var project } => new ListRead.Allowed(await ViewsAsync(project.Id, cancellationToken)),
            GateResult.Denied => new ListRead.Denied(),
            _ => new ListRead.Unreachable(),
        };

    /// <summary>Appends a repository after the last one; the first a project gets is its primary.</summary>
    public async Task<RepoWrite> AddAsync(Guid userId, Guid projectId, ProjectRepoBody? body, CancellationToken cancellationToken)
    {
        switch (await gate.WriteGrantedAsync(userId, projectId, ProjectSettings, cancellationToken))
        {
            case GateResult.Allowed { Project: var project }:
                var existing = await RowsAsync(project.Id, cancellationToken);
                var (values, errors) = Validate(body, existing, null);
                var choice = RepoStackChoice.Of(body?.StackId ?? default);
                var refusals = await WithStackErrorsAsync(errors, choice, project.Id, cancellationToken);
                if (values is null || refusals.Count > 0)
                {
                    return new RepoWrite.Invalid(refusals);
                }

                var position = existing.Count == 0 ? 0 : existing[^1].Position + 1;
                var now = time.GetUtcNow();
                var created = RepoEntity.Add(ids.NewId(), CompanyId, project.Id, position, values, userId, now);
                created.Restack(choice is RepoStackChoice.Set added ? added.StackId : null, userId, now);
                db.Add(created);
                await db.SaveChangesAsync(cancellationToken);
                return new RepoWrite.Created(ViewOf(created, LowestOf([.. existing, created])));
            case GateResult.Denied:
                return new RepoWrite.Forbidden();
            default:
                return new RepoWrite.NotFound();
        }
    }

    public async Task<RepoWrite> UpdateAsync(
        Guid userId, Guid projectId, Guid repositoryId, ProjectRepoBody? body, CancellationToken cancellationToken)
    {
        switch (await gate.WriteGrantedAsync(userId, projectId, ProjectSettings, cancellationToken))
        {
            case GateResult.Allowed { Project: var project }:
                var existing = await RowsAsync(project.Id, cancellationToken);
                if (existing.FirstOrDefault(row => row.Id == repositoryId) is not { } row)
                {
                    return new RepoWrite.NotFound();
                }

                var (values, errors) = Validate(body, existing, repositoryId);
                var choice = RepoStackChoice.Of(body?.StackId ?? default);
                var refusals = await WithStackErrorsAsync(errors, choice, project.Id, cancellationToken);
                if (values is null || refusals.Count > 0)
                {
                    return new RepoWrite.Invalid(refusals);
                }

                var now = time.GetUtcNow();
                row.Apply(values, userId, now);
                switch (choice)
                {
                    case RepoStackChoice.Clear:
                        row.Restack(null, userId, now);
                        break;
                    case RepoStackChoice.Set chosen:
                        row.Restack(chosen.StackId, userId, now);
                        break;
                }

                await db.SaveChangesAsync(cancellationToken);
                return new RepoWrite.Updated(ViewOf(row, LowestOf(existing)));
            case GateResult.Denied:
                return new RepoWrite.Forbidden();
            default:
                return new RepoWrite.NotFound();
        }
    }

    public async Task<RepoWrite> DeleteAsync(Guid userId, Guid projectId, Guid repositoryId, CancellationToken cancellationToken)
    {
        switch (await gate.WriteGrantedAsync(userId, projectId, ProjectSettings, cancellationToken))
        {
            case GateResult.Allowed { Project: var project }:
                var row = await db.Set<RepoEntity>()
                    .FirstOrDefaultAsync(candidate => candidate.Id == repositoryId && candidate.ProjectId == project.Id, cancellationToken);
                if (row is null)
                {
                    return new RepoWrite.NotFound();
                }

                db.Remove(row);
                await db.SaveChangesAsync(cancellationToken);
                return new RepoWrite.Deleted();
            case GateResult.Denied:
                return new RepoWrite.Forbidden();
            default:
                return new RepoWrite.NotFound();
        }
    }

    /// <summary>
    /// <paramref name="errors"/> plus the one on <c>stackId</c>: a stack that is not an active stack of this project, or an id that
    /// is not one, is a <c>400</c> on the field (plan 036). Without a <see cref="IProjectStacks"/> in the host no stack is known.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> WithStackErrorsAsync(
        IReadOnlyDictionary<string, IReadOnlyList<string>> errors,
        RepoStackChoice choice,
        Guid projectId,
        CancellationToken cancellationToken)
    {
        var refused = choice switch
        {
            RepoStackChoice.Unreadable => "Send a stack's id, or null for none.",
            RepoStackChoice.Set chosen when !await IsActiveStackAsync(projectId, chosen.StackId, cancellationToken) =>
                "Choose an active stack of this project, or send null for none.",
            _ => null,
        };
        return refused is null
            ? errors
            : new Dictionary<string, IReadOnlyList<string>>(errors, StringComparer.Ordinal) { ["stackId"] = [refused] };
    }

    private async Task<bool> IsActiveStackAsync(Guid projectId, Guid stackId, CancellationToken cancellationToken)
    {
        foreach (var directory in stacks)
        {
            if (await directory.IsActiveInProjectAsync(projectId, stackId, cancellationToken))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The five values, each required, trimmed and under its ceiling, and the name unique in the project without case; the
    /// values are null when any is wrong, and the errors say which.
    /// </summary>
    internal static (ProjectRepoValues? Values, IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) Validate(
        ProjectRepoBody? body, IReadOnlyList<RepoEntity> existing, Guid? editing)
    {
        var errors = new FieldErrors();
        var values = Check(body, existing, editing, errors);
        return (errors.IsEmpty ? values : null, errors.ToDictionary());
    }

    private static ProjectRepoValues? Check(
        ProjectRepoBody? body, IReadOnlyList<RepoEntity> existing, Guid? editing, FieldErrors errors)
    {
        if (body is null)
        {
            errors.Add("name", "Send the repository's details.");
            return null;
        }

        var name = Required(errors, "name", body.Name, MaxName,
            "Give the repository a name, so it can be told apart in the list.");
        var url = Required(errors, "url", body.Url, MaxUrl,
            "Give the repository's clone URL — it is what somebody is told to check out.");
        var branch = Required(errors, "defaultBranch", body.DefaultBranch, MaxBranch, "Name the branch work starts from.");
        var subdirectory = Required(errors, "subdirectory", body.Subdirectory, MaxSubdirectory,
            "Give the working subdirectory, or \"/\" for the repository root.");
        var buildCommand = Required(errors, "buildCommand", body.BuildCommand, MaxBuildCommand,
            "Give the command that verifies this repository. One per repository, never one per project: a wrapper says "
            + "\"the build broke\" without saying which stack.");
        if (name is not null && existing.Any(row => row.Id != editing && string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            errors.Set("name", $"This project already has a repository called \"{name}\". Two rows with one name is two rows "
                + "nobody can tell apart.");
        }

        return name is null || url is null || branch is null || subdirectory is null || buildCommand is null
            ? null
            : new ProjectRepoValues(name, url, branch, subdirectory, buildCommand);
    }

    private static string? Required(FieldErrors errors, string field, string? value, int max, string missing)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            errors.Add(field, missing);
            return null;
        }

        if (trimmed.Length > max)
        {
            errors.Add(field, $"Keep this to {max} characters or fewer.");
            return null;
        }

        return trimmed;
    }

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private Task<List<RepoEntity>> RowsAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<RepoEntity>()
            .Where(row => row.ProjectId == projectId)
            .OrderBy(row => row.Position).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);

    private async Task<IReadOnlyList<RepositoryView>> ViewsAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(projectId, cancellationToken);
        var lowest = LowestOf(rows);
        return rows.Select(row => ViewOf(row, lowest)).ToList();
    }

    private static int LowestOf(IReadOnlyCollection<RepoEntity> rows) => rows.Count == 0 ? -1 : rows.Min(row => row.Position);

    private static RepositoryView ViewOf(RepoEntity row, int lowestPosition) =>
        new(
            buildCommand: row.BuildCommand,
            defaultBranch: row.DefaultBranch,
            id: row.Id,
            name: row.Name,
            position: row.Position,
            primary: row.Position == lowestPosition,
            stackId: row.StackId,
            subdirectory: row.Subdirectory,
            url: row.Url);

    /// <summary>What the list read came to: 404 unreachable, 403 visible without <c>project:read</c> (a token pin can do that).</summary>
    internal abstract record ListRead
    {
        private ListRead()
        {
        }

        public sealed record Allowed(IReadOnlyList<RepositoryView> Views) : ListRead;

        public sealed record Denied : ListRead;

        public sealed record Unreachable : ListRead;
    }
}
