using Microsoft.EntityFrameworkCore;
using Tcms.Documentation.Persistence;
using Tcms.Storage;
using Tcms.Tenancy.Persistence;
using ArtifactRow = Tcms.Documentation.Persistence.Artifact;

namespace Tcms.Documentation.Artifacts;

/// <summary>The register's reads — the Java <c>ArtifactService</c>. Both cost what reading the project costs.</summary>
internal sealed class ArtifactService(
    TcmsDbContext db, ProjectScope scope, ArtifactViews views, ArtifactFiles files, IAttachmentStore store)
{
    /// <summary>
    /// The project's register, or a plan's: the plan's own rows first, then the project's marked as inherited. A scope and a plan that
    /// disagree are refused before anything is read.
    /// </summary>
    public async Task<ArtifactRead> RegisterAsync(
        Guid userId, Guid projectId, string requestedScope, Guid? planId, CancellationToken cancellationToken)
    {
        if (ScopeErrors(requestedScope, planId) is { } errors)
        {
            return new ArtifactRead.Invalid(errors);
        }

        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return new ArtifactRead.NotFound();
        }

        List<(ArtifactRow Row, bool Inherited)> rows = [];
        if (planId is { } plan)
        {
            rows.AddRange((await Ordered(projectId, ArtifactScopes.Plan).Where(row => row.PlanId == plan).ToListAsync(cancellationToken))
                .Select(row => (row, false)));
        }

        rows.AddRange((await Ordered(projectId, ArtifactScopes.Project).ToListAsync(cancellationToken))
            .Select(row => (row, planId is not null)));
        return new ArtifactRead.Register(await views.RenderAsync(projectId, rows, cancellationToken));
    }

    /// <summary>The bytes of an uploaded artifact. Null for a reference, and for a row whose file is gone: a 404 either way.</summary>
    public async Task<FileDownload?> OpenFileAsync(Guid userId, Guid projectId, Guid artifactId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await db.Set<ArtifactRow>().AsNoTracking().SingleOrDefaultAsync(
                row => row.ProjectId == projectId && row.Id == artifactId, cancellationToken) is not { } artifact
            || await files.ForArtifactAsync(artifact, cancellationToken) is not { } file)
        {
            return null;
        }

        return store.Open(file.StorageKey) is { } blob ? new FileDownload(file.Filename, file.ContentType, blob) : null;
    }

    internal static IReadOnlyDictionary<string, IReadOnlyList<string>>? ScopeErrors(string requestedScope, Guid? planId)
    {
        var errors = new FieldErrors();
        if (requestedScope is not (ArtifactScopes.Project or ArtifactScopes.Plan))
        {
            errors.Add("scope", "Choose PROJECT or PLAN.");
        }
        else if (requestedScope == ArtifactScopes.Plan != planId is not null)
        {
            errors.Add("planId", requestedScope == ArtifactScopes.Plan
                ? "A plan register needs the plan it is about."
                : "A project register is not about one plan.");
        }

        return errors.IsEmpty ? null : errors.ToDictionary();
    }

    private IQueryable<ArtifactRow> Ordered(Guid projectId, string rowScope) =>
        db.Set<ArtifactRow>().AsNoTracking()
            .Where(row => row.ProjectId == projectId && row.Scope == rowScope)
            .OrderBy(row => row.Category)
            .ThenBy(row => row.Title);
}
