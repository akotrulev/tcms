using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Documentation.Persistence;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using DocBlockRow = Tcms.Documentation.Persistence.DocBlock;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;

namespace Tcms.Documentation.Pages;

/// <summary>
/// The page writes — the Java <c>DocPageWriteService</c>. Each gates, refuses before it mutates anything, and commits the rows, the
/// version, the audit row and the event together.
/// </summary>
internal sealed class DocPageWriteService(
    TcmsDbContext db,
    ProjectScope scope,
    BlockLinks blockLinks,
    PageAttachments attachments,
    PageVersions versions,
    IDisplayKeys displayKeys,
    IOutbox outbox,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IDocPageWriteService
{
    private const string EditDoc = "doc:edit";
    private const string PublishDoc = "doc:publish";
    private const string IdempotencyIndex = "doc_page_created_idempotency_key_idx";

    /// <summary>The longest <c>Idempotency-Key</c> stored, the contract's <c>maxLength</c>.</summary>
    public const int MaxIdempotencyKey = 200;

    // backend/src/main/java/com/tcms/documentation/DocBlockRepository.java:50
    private const string LinksTargeting = """
        SELECT COUNT(*) AS "Value"
          FROM doc_link dl
         WHERE dl.company_id = @companyId
           AND dl.target_block_id = ANY(@blockIds)
        """;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<DocPageWrite> CreateAsync(
        Guid userId, Guid projectId, DocPageBody body, string? idempotencyKey, CancellationToken cancellationToken) =>
        SaveAsync(userId, projectId, () => ApplyCreateAsync(userId, projectId, body, idempotencyKey, cancellationToken), cancellationToken);

    /// <param name="expectedVersion">The <c>lockVersion</c> the client read, or null for last-write-wins.</param>
    public Task<DocPageWrite> EditAsync(
        Guid userId, Guid projectId, Guid pageId, DocPageBody body, long? expectedVersion, CancellationToken cancellationToken) =>
        SaveAsync(
            userId,
            projectId,
            () => ApplyEditAsync(userId, projectId, pageId, body, expectedVersion, cancellationToken),
            cancellationToken);

    public async Task<DocPageWrite> SetStatusAsync(
        Guid userId, Guid projectId, Guid pageId, DocPageStatusBody body, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, PublishDoc, cancellationToken) is { } refused)
        {
            return refused;
        }

        if (DocPageStatuses.Parse(body.Status) is not { } target)
        {
            return new DocPageWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["status"] = ["Choose a status: DRAFT, PUBLISHED or ARCHIVED."],
            });
        }

        if (await LivePageAsync(projectId, pageId, cancellationToken) is not { } page)
        {
            return new DocPageWrite.NotFound();
        }

        var now = time.GetUtcNow();
        var previous = page.Status;
        page.ApplyStatus(target, userId, now);
        if (previous != target)
        {
            Audit(page, userId, "doc_page.status_changed", now);
        }

        if (!await TrySaveAsync(cancellationToken))
        {
            return new DocPageWrite.Stale();
        }

        return new DocPageWrite.Updated(DocPageViews.Detail(
            page,
            await BlocksOfAsync(page.Id, cancellationToken),
            await blockLinks.ForPageAsync(projectId, page.Id, cancellationToken),
            await attachments.ForPageAsync(CompanyId, projectId, page.Id, cancellationToken)));
    }

    /// <summary>Soft-deletes a page with no child page and no link into its blocks.</summary>
    public async Task<DocPageWrite> DeleteAsync(Guid userId, Guid projectId, Guid pageId, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, EditDoc, cancellationToken) is { } refused)
        {
            return refused;
        }

        if (await LivePageAsync(projectId, pageId, cancellationToken) is not { } page)
        {
            return new DocPageWrite.NotFound();
        }

        var children = await db.Set<DocPageRow>()
            .CountAsync(child => child.ParentId == page.Id && child.DeletedAt == null, cancellationToken);
        if (children > 0)
        {
            return new DocPageWrite.WouldBreak(children, 0);
        }

        var links = await LinksTargetingAsync(await BlocksOfAsync(page.Id, cancellationToken), cancellationToken);
        if (links > 0)
        {
            return new DocPageWrite.WouldBreak(0, links);
        }

        var now = time.GetUtcNow();
        page.SoftDelete(userId, now);
        Audit(page, userId, "doc_page.deleted", now);
        return await TrySaveAsync(cancellationToken) ? new DocPageWrite.Deleted() : new DocPageWrite.Stale();
    }

    /// <summary>Makes a tracked page the document of a subject. Ungated: the caller has passed the gate on its project.</summary>
    public async Task AdoptAsync(
        DocPageRow page, string subjectType, Guid subjectId, Guid userId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        page.LinkTo(subjectType, subjectId, userId, now);
        AuditSubject(page, userId, "doc_page.subject_linked", subjectType, subjectId, now);

        // No version row: nothing was authored.
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Releases a tracked page's subject and keeps the page. Ungated, as <see cref="AdoptAsync"/>.</summary>
    public async Task ReleaseAsync(DocPageRow page, Guid userId, CancellationToken cancellationToken)
    {
        var (subjectType, subjectId) = (page.SubjectType, page.SubjectId);
        var now = time.GetUtcNow();
        page.UnlinkSubject(userId, now);
        AuditSubject(page, userId, "doc_page.subject_unlinked", subjectType, subjectId, now);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<DocPageWrite> ApplyCreateAsync(
        Guid userId, Guid projectId, DocPageBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        // FIRST, before validating: a retry of a create that succeeded answers with the page it made, even if the body drifted.
        if (await ReplayOfAsync(projectId, idempotencyKey, cancellationToken) is { } replay)
        {
            return replay;
        }

        var parent = body.ParentId is { } parentId ? await LivePageAsync(projectId, parentId, cancellationToken) : null;
        return PageContent.ValidateCreate(body, parent is not null) switch
        {
            PageCheck.Valid valid => await WriteNewAsync(userId, projectId, parent, valid, idempotencyKey, cancellationToken),
            PageCheck.Invalid invalid => new DocPageWrite.Invalid(invalid.Errors),
            _ => throw new InvalidOperationException("Unknown page validation outcome."),
        };
    }

    /// <summary>The answer a key already settles — the page it made, or the key being too long — and null when the write should run.</summary>
    private async Task<DocPageWrite?> ReplayOfAsync(Guid projectId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (idempotencyKey is null)
        {
            return null;
        }

        if (idempotencyKey.Length > MaxIdempotencyKey)
        {
            return new DocPageWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["Idempotency-Key"] = [$"Send a key of at most {MaxIdempotencyKey} characters."],
            });
        }

        var already = await db.Set<DocPageRow>().AsNoTracking()
            .SingleOrDefaultAsync(page => page.ProjectId == projectId && page.CreatedIdempotencyKey == idempotencyKey, cancellationToken);
        return already is null
            ? null
            : new DocPageWrite.Replayed(
                DocPageViews.Detail(already, await BlocksOfAsync(already.Id, cancellationToken), PageLinks.None, []));
    }

    private async Task<DocPageWrite> WriteNewAsync(
        Guid userId,
        Guid projectId,
        DocPageRow? parent,
        PageCheck.Valid valid,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var allocated = await displayKeys.AllocateAsync(DisplayKeyEntityType.DocPage, 1, cancellationToken);
        var page = DocPageRow.Create(
            ids.NewId(), companyId, projectId, await SpaceOfAsync(projectId, cancellationToken), parent,
            allocated.KeyAt(0), allocated.SeqAt(0), valid.Title, userId, idempotencyKey, now);
        List<DocBlockRow> blocks =
        [
            .. (valid.Blocks ?? []).Select((draft, position) =>
                DocBlockRow.Create(ids.NewId(), companyId, page.Id, position, draft.BlockType, draft.Content.ToColumn())),
        ];
        db.Add(page);
        db.AddRange(blocks);
        versions.AddInitial(page, blocks, userId, now);
        Audit(page, userId, "doc_page.created", now);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: IdempotencyIndex })
        {
            // Two requests of one intent raced past the read: the loser answers with the winner's page.
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return await ReplayOfAsync(projectId, idempotencyKey, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its page is not readable.");
        }

        await transaction.CommitAsync(cancellationToken);
        return new DocPageWrite.Created(DocPageViews.Detail(page, blocks, PageLinks.None, []));
    }

    private async Task<DocPageWrite> ApplyEditAsync(
        Guid userId, Guid projectId, Guid pageId, DocPageBody body, long? expectedVersion, CancellationToken cancellationToken)
    {
        if (await LivePageAsync(projectId, pageId, cancellationToken) is not { } page)
        {
            return new DocPageWrite.NotFound();
        }

        if (expectedVersion is { } expected && expected != page.LockVersion)
        {
            return new DocPageWrite.Stale();
        }

        var existing = await BlocksOfAsync(page.Id, cancellationToken);
        var files = await attachments.ForPageAsync(CompanyId, projectId, page.Id, cancellationToken);
        var check = PageContent.ValidateEdit(
            body, page.ParentId, existing.Select(block => block.Id).ToHashSet(), files.Select(file => file.Id).ToHashSet());
        if (check is not PageCheck.Valid valid)
        {
            return new DocPageWrite.Invalid(((PageCheck.Invalid)check).Errors);
        }

        var plan = valid.Blocks is null ? null : PageContent.Reconcile(existing, valid.Blocks);
        if (plan is not null && await LinksTargetingAsync(plan.Removed, cancellationToken) is > 0 and var links)
        {
            return new DocPageWrite.WouldBreak(0, links);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = time.GetUtcNow();
        page.Retitle(valid.Title, userId, now);
        var blocks = plan is null ? existing : Apply(page, plan);

        // The page goes first: its lock_version check holds the row, so a concurrent edit is refused before it inserts a version.
        if (!await TrySaveAsync(cancellationToken))
        {
            return new DocPageWrite.Stale();
        }

        await versions.RecordEditAsync(page, blocks, userId, now, cancellationToken);
        Audit(page, userId, "doc_page.edited", now);
        await outbox.RecordCoalescedAsync(OutboxEvents.DocLinksChanged, cancellationToken);
        if (!await TrySaveAsync(cancellationToken))
        {
            return new DocPageWrite.Stale();
        }

        var pageLinks = await blockLinks.ForPageAsync(projectId, page.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new DocPageWrite.Updated(DocPageViews.Detail(page, blocks, pageLinks, files));
    }

    private List<DocBlockRow> Apply(DocPageRow page, PageContent.Reconciliation plan)
    {
        db.RemoveRange(plan.Removed);
        foreach (var rewrite in plan.Rewrites)
        {
            rewrite.Block.Rewrite(rewrite.Position, rewrite.Draft.BlockType, rewrite.Draft.Content.Over(rewrite.Block.Content));
        }

        List<DocBlockRow> added =
        [
            .. plan.Additions.Select(addition => DocBlockRow.Create(
                ids.NewId(), page.CompanyId, page.Id, addition.Position, addition.Draft.BlockType, addition.Draft.Content.ToColumn())),
        ];
        db.AddRange(added);
        return [.. plan.Rewrites.Select(rewrite => rewrite.Block), .. added];
    }

    /// <summary>One create or edit, gated, under the save span and counted by what came of it.</summary>
    private async Task<DocPageWrite> SaveAsync(
        Guid userId, Guid projectId, Func<Task<DocPageWrite>> write, CancellationToken cancellationToken)
    {
        using var activity = DocumentationTelemetry.Source.StartActivity(DocumentationTelemetry.PageSaveSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await RefusalAsync(userId, projectId, EditDoc, cancellationToken) ?? await write();
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            var counted = outcome switch
            {
                DocPageWrite.Created => "created",
                DocPageWrite.Updated => "edited",
                DocPageWrite.Replayed => null,
                _ => "refused",
            };
            if (counted is not null)
            {
                DocumentationTelemetry.PagesSaved.Add(1, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, counted));
            }

            return outcome;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<DocPageWrite?> RefusalAsync(
        Guid userId, Guid projectId, string permission, CancellationToken cancellationToken) =>
        await scope.GateAsync(userId, projectId, permission, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => null,
            ProjectScope.Gate.Denied => new DocPageWrite.Forbidden(),
            _ => new DocPageWrite.NotFound(),
        };

    /// <summary>False when the page's <c>lock_version</c> had moved: somebody else saved first.</summary>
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

    private Task<DocPageRow?> LivePageAsync(Guid projectId, Guid pageId, CancellationToken cancellationToken) =>
        db.Set<DocPageRow>()
            .SingleOrDefaultAsync(page => page.Id == pageId && page.ProjectId == projectId && page.DeletedAt == null, cancellationToken);

    private Task<List<DocBlockRow>> BlocksOfAsync(Guid pageId, CancellationToken cancellationToken) =>
        db.Set<DocBlockRow>().Where(block => block.PageId == pageId).OrderBy(block => block.Position).ToListAsync(cancellationToken);

    private async Task<Guid> SpaceOfAsync(Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<DocSpace>()
            .Where(space => space.ProjectId == projectId)
            .OrderBy(space => space.Id)
            .Select(space => (Guid?)space.Id)
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new InvalidOperationException(
            $"Project {projectId} has no documentation space. Re-run provision-company for its company: the command is idempotent "
            + "and tcms_seed_project_defaults seeds the space.");

    private async Task<long> LinksTargetingAsync(IReadOnlyList<DocBlockRow> blocks, CancellationToken cancellationToken)
    {
        if (blocks.Count == 0)
        {
            return 0;
        }

        return await db.Database
            .SqlQueryRaw<long>(
                LinksTargeting,
                new NpgsqlParameter<Guid>("companyId", CompanyId),
                new NpgsqlParameter<Guid[]>("blockIds", [.. blocks.Select(block => block.Id)]))
            .SingleAsync(cancellationToken);
    }

    private void Audit(DocPageRow page, Guid userId, string action, DateTimeOffset now) =>
        Record(page, userId, action, Changes(page), now);

    private void AuditSubject(
        DocPageRow page, Guid userId, string action, string? subjectType, Guid? subjectId, DateTimeOffset now)
    {
        var changes = Changes(page);
        changes["subjectType"] = subjectType;
        changes["subjectId"] = subjectId?.ToString();
        Record(page, userId, action, changes, now);
    }

    private static JsonObject Changes(DocPageRow page) =>
        new() { ["key"] = page.Key, ["title"] = page.Title, ["status"] = page.Status };

    private void Record(DocPageRow page, Guid userId, string action, JsonObject changes, DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(), page.CompanyId, page.ProjectId, userId, token.Token?.TokenId, action, "doc_page", [page.Id],
            changes.ToJsonString(), now));
}
