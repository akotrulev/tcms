using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Documentation.Persistence;
using Tcms.Documentation.Plans;
using Tcms.Http;
using Tcms.Storage;
using Tcms.Storage.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ArtifactRow = Tcms.Documentation.Persistence.Artifact;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;

namespace Tcms.Documentation.Artifacts;

/// <summary>
/// The register's writes — the Java <c>ArtifactWriteService</c>. Every write costs <c>project:contribute</c>. A create and an edit are
/// decided on the row's scope (the <c>PLAN_SCOPE</c> mechanism, which no grant uses), a delete on the key alone.
/// </summary>
internal sealed class ArtifactWriteService(
    TcmsDbContext db,
    ProjectScope scope,
    PlanFacts plans,
    ReportFacts reports,
    ArtifactViews views,
    ArtifactFiles files,
    IAttachmentStore store,
    WriteSpan spans,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IArtifactWriteService
{
    private const string Contribute = "project:contribute";
    private const string AuditTarget = "ARTIFACT";
    private const string IdempotencyIndex = "artifact_created_idempotency_key_idx";

    /// <summary>The longest <c>Idempotency-Key</c> stored, for a reference and for an upload alike.</summary>
    public const int MaxIdempotencyKey = 200;

    // backend/src/main/java/com/tcms/documentation/ArtifactRepository.java:125
    private const string Superseding = """
        SELECT EXISTS (SELECT 1 FROM artifact WHERE superseded_by_id = @artifactId) AS "Value"
        """;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<ArtifactWrite> CreateAsync(
        Guid userId, Guid projectId, ArtifactBody body, string? idempotencyKey, CancellationToken cancellationToken) =>
        TracedAsync(
            userId, projectId, DocumentationTelemetry.Create,
            () => RegisterAsync(userId, projectId, body, null, idempotencyKey, cancellationToken));

    /// <summary>A file arrives with its registration and cannot arrive after it: replacing the document is superseding it.</summary>
    public async Task<ArtifactWrite> CreateFileAsync(
        Guid userId, Guid projectId, ArtifactFileBody body, BlobUpload upload, string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var outcome = await spans.RunAsync(
            DocumentationTelemetry.FileUploadSpan, userId, projectId,
            new KeyValuePair<string, string>(DocumentationTelemetry.OwnerTag, DocumentationTelemetry.ArtifactOwner),
            () => TracedAsync(
                userId, projectId, DocumentationTelemetry.Create,
                () => RegisterAsync(userId, projectId, body.AsRegistration(), upload, idempotencyKey, cancellationToken)));
        switch (outcome)
        {
            case ArtifactWrite.Created:
                DocumentationTelemetry.CountStoredFile(DocumentationTelemetry.ArtifactOwner, upload.SizeBytes);
                break;
            case ArtifactWrite.Replayed:
                break;
            default:
                DocumentationTelemetry.CountRefusedFile(DocumentationTelemetry.ArtifactOwner);
                break;
        }

        return outcome;
    }

    /// <summary>Corrects the title, category and description. A replaced row may be corrected; a sign-off record may not.</summary>
    public Task<ArtifactWrite> EditAsync(
        Guid userId, Guid projectId, Guid artifactId, ArtifactEditBody body, CancellationToken cancellationToken) =>
        TracedAsync(userId, projectId, DocumentationTelemetry.Edit, async () =>
        {
            if (await RefusalAsync(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (await FindAsync(projectId, artifactId, cancellationToken) is not { } artifact)
            {
                return new ArtifactWrite.NotFound();
            }

            if (!await HoldsAtScopeAsync(userId, projectId, artifact.Scope, cancellationToken))
            {
                return new ArtifactWrite.ForbiddenAtScope();
            }

            var check = ArtifactRules.ValidateCorrection(body);
            if (check is not ArtifactCheck.Correction(var title, var category, var description))
            {
                return new ArtifactWrite.Invalid(((ArtifactCheck.Invalid)check).Errors);
            }

            if (artifact.WriteOnce)
            {
                return new ArtifactWrite.Unchangeable(
                    "This is a sign-off record, and the register keeps those as they were signed. Supersede it with a correction "
                    + "instead.");
            }

            if (title != artifact.Title || category != artifact.Category || description != artifact.Description)
            {
                var now = time.GetUtcNow();
                artifact.Amend(title, category, description, userId, now);
                Audit(
                    artifact, projectId, userId, "ARTIFACT_AMENDED",
                    new JsonObject { ["title"] = artifact.Title, ["category"] = artifact.Category }, now);
                if (!await TrySaveAsync(cancellationToken))
                {
                    return new ArtifactWrite.Stale();
                }
            }

            return new ArtifactWrite.Updated(await views.RenderAsync(projectId, artifact, cancellationToken));
        });

    /// <summary>Archives a row or restores it. Setting the status it has answers with the row and records nothing.</summary>
    public Task<ArtifactWrite> SetStatusAsync(
        Guid userId, Guid projectId, Guid artifactId, ArtifactStatusBody body, CancellationToken cancellationToken) =>
        TracedAsync(userId, projectId, DocumentationTelemetry.SetStatus, async () =>
        {
            if (await RefusalAsync(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (ArtifactRules.ParseCirculation(body.Status) is not { } target)
            {
                return new ArtifactWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["status"] =
                    [
                        "Choose a status: ACTIVE or ARCHIVED. An artifact becomes SUPERSEDED by having a replacement registered "
                        + "against it, so it cannot be set here.",
                    ],
                });
            }

            if (await FindAsync(projectId, artifactId, cancellationToken) is not { } artifact)
            {
                return new ArtifactWrite.NotFound();
            }

            if (!await HoldsAtScopeAsync(userId, projectId, artifact.Scope, cancellationToken))
            {
                return new ArtifactWrite.ForbiddenAtScope();
            }

            if (artifact.Status == ArtifactStatuses.Superseded)
            {
                return new ArtifactWrite.Unchangeable(
                    "A newer artifact has replaced this one, so the register keeps it as the record of what it replaced. Archive the "
                    + "replacement instead if the document is no longer relevant.");
            }

            var now = time.GetUtcNow();
            var previous = artifact.Status;
            artifact.Circulate(target, userId, now);
            if (previous != target)
            {
                Audit(
                    artifact, projectId, userId, "ARTIFACT_STATUS_CHANGED",
                    new JsonObject { ["title"] = artifact.Title, ["from"] = previous, ["to"] = artifact.Status }, now);
            }

            return await TrySaveAsync(cancellationToken)
                ? new ArtifactWrite.Updated(await views.RenderAsync(projectId, artifact, cancellationToken))
                : new ArtifactWrite.Stale();
        });

    /// <summary>Removes a mis-registration, and its file with it. A sign-off record and a replacement are kept.</summary>
    public Task<ArtifactWrite> DeleteAsync(Guid userId, Guid projectId, Guid artifactId, CancellationToken cancellationToken) =>
        TracedAsync(userId, projectId, DocumentationTelemetry.Delete, async () =>
        {
            if (await RefusalAsync(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (await FindAsync(projectId, artifactId, cancellationToken) is not { } artifact)
            {
                return new ArtifactWrite.NotFound();
            }

            if (artifact.WriteOnce)
            {
                return new ArtifactWrite.Undeletable(
                    "This is a sign-off record, and the register keeps those for the audit trail. Supersede it with a correction "
                    + "instead.");
            }

            if (await IsSupersedingAsync(artifact.Id, cancellationToken))
            {
                return new ArtifactWrite.Undeletable(
                    "Another artifact was superseded by this one. Deleting it would leave that record pointing at nothing.");
            }

            return await RemoveAsync(userId, projectId, artifact, cancellationToken);
        });

    /// <summary>The key is asked before the body is validated: a retry answers with what it made, and writes no second blob.</summary>
    private async Task<ArtifactWrite> RegisterAsync(
        Guid userId, Guid projectId, ArtifactBody body, BlobUpload? upload, string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, Contribute, cancellationToken) is { } refused)
        {
            return refused;
        }

        if (await ReplayOfAsync(projectId, idempotencyKey, cancellationToken) is { } replay)
        {
            return replay;
        }

        var facts = await FactsAsync(projectId, body, cancellationToken);
        var check = ArtifactRules.Validate(body, upload is not null, facts);
        if (check is not ArtifactCheck.Registration(var registration))
        {
            return new ArtifactWrite.Invalid(((ArtifactCheck.Invalid)check).Errors);
        }

        if (!await HoldsAtScopeAsync(userId, projectId, registration.Scope, cancellationToken))
        {
            return new ArtifactWrite.ForbiddenAtScope();
        }

        return await WriteNewAsync(userId, projectId, registration, facts.Replaced, upload, idempotencyKey, cancellationToken);
    }

    /// <summary>
    /// The bytes staged, then the rows written and the bytes moved under their key in one transaction: a file does not roll back, so a
    /// failed insert leaves no bytes and a failed move leaves no row. The attachment is saved before the artifact, whose foreign key the
    /// model does not know.
    /// Two requests of one key may both pass the read: the loser answers with the winner's artifact.
    /// </summary>
    private async Task<ArtifactWrite> WriteNewAsync(
        Guid userId, Guid projectId, NewArtifact registration, ArtifactRow? replaced, BlobUpload? upload, string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var now = time.GetUtcNow();
        var artifactId = ids.NewId();
        var key = BlobUpload.Key(companyId, artifactId, ids);
        using var staged = upload is null ? null : await store.PutStreamAsync(key, upload.Content, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        AttachmentRow? file = null;
        if (upload is not null && staged is not null)
        {
            file = AttachmentRow.ForArtifact(
                ids.NewId(), companyId, projectId, artifactId, key, upload, staged.Written, userId, now);
            db.Add(file);
            await db.SaveChangesAsync(cancellationToken);
        }

        var artifact = ArtifactRow.Register(artifactId, companyId, projectId, registration, file?.Id, userId, idempotencyKey, now);
        db.Add(artifact);
        Audit(artifact, projectId, userId, "ARTIFACT_REGISTERED", Described(artifact), now);
        if (replaced is not null)
        {
            replaced.SupersededBy(artifact.Id, userId, now);
            Audit(
                replaced, projectId, userId, "ARTIFACT_SUPERSEDED",
                new JsonObject
                {
                    ["title"] = replaced.Title,
                    ["supersededBy"] = artifact.Id.ToString(),
                    ["supersededByTitle"] = artifact.Title,
                },
                now);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ArtifactWrite.Stale();
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: IdempotencyIndex })
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return await ReplayOfAsync(projectId, idempotencyKey, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its artifact is not readable.");
        }

        staged?.Publish();
        await transaction.CommitAsync(cancellationToken);
        return new ArtifactWrite.Created(await views.RenderAsync(projectId, artifact, cancellationToken));
    }

    /// <summary>The artifact row goes first (its foreign key points at the attachment), then the attachment row, then the bytes.</summary>
    private async Task<ArtifactWrite> RemoveAsync(
        Guid userId, Guid projectId, ArtifactRow artifact, CancellationToken cancellationToken)
    {
        var file = await files.ForArtifactAsync(artifact, cancellationToken);
        var now = time.GetUtcNow();
        var content = Described(artifact);
        content["status"] = artifact.Status;
        if (artifact.ExternalUrl is not null)
        {
            content["url"] = artifact.ExternalUrl;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        Audit(artifact, projectId, userId, "ARTIFACT_REMOVED", content, now);
        db.Remove(artifact);
        if (!await TrySaveAsync(cancellationToken))
        {
            return new ArtifactWrite.Stale();
        }

        if (file is not null)
        {
            db.Remove(file);
            await db.SaveChangesAsync(cancellationToken);
            store.Delete(file.StorageKey);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ArtifactWrite.Deleted();
    }

    private Task<ArtifactWrite> TracedAsync(Guid userId, Guid projectId, string operation, Func<Task<ArtifactWrite>> write) =>
        spans.RunAsync(
            DocumentationTelemetry.ArtifactWriteSpan, userId, projectId,
            new KeyValuePair<string, string>(DocumentationTelemetry.OperationTag, operation), write);

    /// <summary>The answer a key already settles — the artifact it registered, or the key being too long — and null when the write should run.</summary>
    private async Task<ArtifactWrite?> ReplayOfAsync(Guid projectId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (idempotencyKey is null)
        {
            return null;
        }

        if (idempotencyKey.Length > MaxIdempotencyKey)
        {
            return new ArtifactWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["Idempotency-Key"] = [$"Send a key of at most {MaxIdempotencyKey} characters."],
            });
        }

        var already = await db.Set<ArtifactRow>().AsNoTracking().SingleOrDefaultAsync(
            row => row.ProjectId == projectId && row.CreatedIdempotencyKey == idempotencyKey, cancellationToken);
        return already is null
            ? null
            : new ArtifactWrite.Replayed(await views.RenderAsync(projectId, already, cancellationToken));
    }

    private async Task<ArtifactFacts> FactsAsync(Guid projectId, ArtifactBody body, CancellationToken cancellationToken) =>
        new(
            PlanExists: body.PlanId is { } planId && await plans.ExistsInProjectAsync(projectId, planId, cancellationToken),
            PageIsLive: body.DocPageId is { } pageId
                && await db.Set<DocPageRow>().AnyAsync(
                    page => page.Id == pageId && page.ProjectId == projectId && page.DeletedAt == null, cancellationToken),
            ReportArtifactId: body.ReportJobId is { } jobId
                ? await reports.FindRenderedArtifactInProjectAsync(projectId, jobId, cancellationToken)
                : null,
            Replaced: body.Supersedes is { } replacedId ? await FindAsync(projectId, replacedId, cancellationToken) : null);

    private async Task<ArtifactWrite?> RefusalAsync(
        Guid userId, Guid projectId, string permission, CancellationToken cancellationToken) =>
        await scope.GateAsync(userId, projectId, permission, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => null,
            ProjectScope.Gate.Denied => new ArtifactWrite.Forbidden(),
            _ => new ArtifactWrite.NotFound(),
        };

    private Task<bool> HoldsAtScopeAsync(Guid userId, Guid projectId, string rowScope, CancellationToken cancellationToken) =>
        scope.HoldsOnScopeAsync(userId, projectId, Contribute, rowScope == ArtifactScopes.Plan, cancellationToken);

    private Task<ArtifactRow?> FindAsync(Guid projectId, Guid artifactId, CancellationToken cancellationToken) =>
        db.Set<ArtifactRow>().SingleOrDefaultAsync(row => row.ProjectId == projectId && row.Id == artifactId, cancellationToken);

    private async Task<bool> IsSupersedingAsync(Guid artifactId, CancellationToken cancellationToken) =>
        await db.Database
            .SqlQueryRaw<bool>(Superseding, new NpgsqlParameter<Guid>("artifactId", artifactId))
            .SingleAsync(cancellationToken);

    /// <summary>False when the row's <c>lock_version</c> had moved: somebody else saved first.</summary>
    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private static JsonObject Described(ArtifactRow artifact) =>
        new()
        {
            ["title"] = artifact.Title,
            ["scope"] = artifact.Scope,
            ["kind"] = artifact.Kind,
            ["category"] = artifact.Category,
        };

    private void Audit(
        ArtifactRow artifact, Guid projectId, Guid userId, string action, JsonObject changes, DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(), artifact.CompanyId, projectId, userId, token.Token?.TokenId, action, AuditTarget, [artifact.Id],
            changes.ToJsonString(), now));
}
