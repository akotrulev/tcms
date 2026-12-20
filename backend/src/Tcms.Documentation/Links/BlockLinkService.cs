using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Documentation.Persistence;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;
using DocBlockRow = Tcms.Documentation.Persistence.DocBlock;
using DocLinkRow = Tcms.Documentation.Persistence.DocLink;

namespace Tcms.Documentation.Links;

/// <summary>
/// The links from a case, a suite or an issue to a documentation block — the Java <c>BlockLinkService</c>. A link costs what editing
/// the documentation costs, <c>project:contribute</c>; re-asserting a recorded one writes nothing; removing one is a hard delete, because a
/// withdrawn claim left in the table still reads as one to every count over it.
/// </summary>
internal sealed class BlockLinkService(
    TcmsDbContext db,
    ProjectScope scope,
    CatalogueFacts catalogue,
    LinkAudit audit,
    LinkTrace trace,
    IOutbox outbox,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Kind = DocumentationTelemetry.BlockKind;
    private const string Contribute = "project:contribute";

    public Task<LinkWrite<BlockLink>> LinkAsync(
        Guid userId, Guid projectId, Guid pageId, Guid blockId, BlockLinkBody body, CancellationToken cancellationToken) =>
        trace.RunAsync(Kind, DocumentationTelemetry.Create, userId, projectId, async () =>
        {
            if (await scope.RefusalAsync<BlockLink>(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            var sourceType = LinkSourceTypes.Parse(body.SourceType);
            var relationship = body.Relationship is null ? LinkRelationships.Verifies : LinkRelationships.Parse(body.Relationship);
            if (sourceType is null || body.SourceId is not { } sourceId || relationship is null)
            {
                return new LinkWrite<BlockLink>.Invalid(InputErrors(sourceType, body.SourceId, relationship));
            }

            if (!await IsOnLivePageAsync(projectId, pageId, blockId, cancellationToken)
                || await catalogue.FindAsync(projectId, sourceType, sourceId, cancellationToken) is not { } source)
            {
                return new LinkWrite<BlockLink>.NotFound();
            }

            if (await ExistingAsync(blockId, sourceType, sourceId, cancellationToken) is { } already)
            {
                return new LinkWrite<BlockLink>.Existing(View(already, source));
            }

            var link = await StageAsync(projectId, source, sourceType, blockId, relationship, userId, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return new LinkWrite<BlockLink>.Created(View(link, source));
        });

    /// <summary>
    /// The link a person consented to by accepting a generated proposal. Ungated: the gate was the accept's, and asking again on a
    /// thread with nobody on it could only drop the link after the case exists. The target is checked again, because a page can be
    /// deleted between the accept and the delivery.
    /// </summary>
    /// <returns>Whether a row was staged: false when the target has gone, or when the link is already there (a re-delivery).</returns>
    public async Task<bool> StageAcceptedAsync(
        Guid projectId, Guid pageId, Guid blockId, Guid caseId, string relationship, Guid acceptedBy, CancellationToken cancellationToken)
    {
        if (!await IsOnLivePageAsync(projectId, pageId, blockId, cancellationToken)
            || await catalogue.FindAsync(projectId, LinkSourceTypes.TestCase, caseId, cancellationToken) is not { } source
            || await ExistingAsync(blockId, LinkSourceTypes.TestCase, caseId, cancellationToken) is not null)
        {
            return false;
        }

        await StageAsync(projectId, source, LinkSourceTypes.TestCase, blockId, relationship, acceptedBy, cancellationToken);
        return true;
    }

    public Task<LinkWrite<BlockLink>> UnlinkAsync(
        Guid userId, Guid projectId, Guid pageId, Guid linkId, CancellationToken cancellationToken) =>
        trace.RunAsync(Kind, DocumentationTelemetry.Delete, userId, projectId, async () =>
        {
            if (await scope.RefusalAsync<BlockLink>(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (await InPageAsync(projectId, pageId, linkId, cancellationToken) is not { } link)
            {
                return new LinkWrite<BlockLink>.NotFound();
            }

            // A source since deleted resolves to nothing: the removal is still recorded, by id.
            var source = await catalogue.FindAsync(projectId, link.SourceType, link.SourceId, cancellationToken);
            db.Remove(link);
            audit.Add(link, projectId, userId, LinkAudit.Deleted, Changes(link, source), time.GetUtcNow());
            await outbox.RecordCoalescedAsync(OutboxEvents.DocLinksChanged, cancellationToken);
            return await TrySaveAsync(cancellationToken) ? new LinkWrite<BlockLink>.Deleted() : new LinkWrite<BlockLink>.Stale();
        });

    public Task<LinkWrite<BlockLink>> RelabelAsync(
        Guid userId, Guid projectId, Guid pageId, Guid linkId, LinkRelabelBody body, CancellationToken cancellationToken) =>
        trace.RunAsync(Kind, DocumentationTelemetry.Relabel, userId, projectId, async () =>
        {
            if (await scope.RefusalAsync<BlockLink>(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            // No default, unlike the create: choosing VERIFIES for a caller who did not say would invent a coverage claim.
            if (LinkRelationships.Parse(body.Relationship) is not { } relationship)
            {
                return LinkGate.InvalidRelationship<BlockLink>();
            }

            if (await InPageAsync(projectId, pageId, linkId, cancellationToken) is not { } link
                || await catalogue.FindAsync(projectId, link.SourceType, link.SourceId, cancellationToken) is not { } source)
            {
                return new LinkWrite<BlockLink>.NotFound();
            }

            var now = time.GetUtcNow();
            var changed = link.Relabel(relationship, userId, now);
            if (changed)
            {
                audit.Add(link, projectId, userId, LinkAudit.Relabelled, Changes(link, source), now);
                await outbox.RecordCoalescedAsync(OutboxEvents.DocLinksChanged, cancellationToken);
                if (!await TrySaveAsync(cancellationToken))
                {
                    return new LinkWrite<BlockLink>.Stale();
                }
            }

            return new LinkWrite<BlockLink>.Relabelled(View(link, source), changed);
        });

    internal static Dictionary<string, IReadOnlyList<string>> InputErrors(string? sourceType, Guid? sourceId, string? relationship)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (sourceType is null)
        {
            errors["sourceType"] = ["Choose what is linking: TEST_CASE, SUITE or ISSUE."];
        }

        if (sourceId is null)
        {
            errors["sourceId"] = ["Choose a test case, a suite or an issue."];
        }

        if (relationship is null)
        {
            errors["relationship"] = [LinkRelationships.Choose];
        }

        return errors;
    }

    private static JsonObject Changes(DocLinkRow link, CatalogueRef? source) =>
        new()
        {
            ["sourceType"] = link.SourceType,
            ["sourceKey"] = source?.Key,
            ["blockId"] = link.TargetBlockId?.ToString(),
            ["relationship"] = link.Relationship,
        };

    private static BlockLink View(DocLinkRow link, CatalogueRef source) =>
        new(
            id: link.Id,
            relationship: ContractEnum.Parse<BlockLinkRelationship>(link.Relationship),
            sourceId: source.Id,
            sourceKey: source.Key,
            sourceTitle: source.Title,
            sourceType: ContractEnum.Parse<BlockLinkSourceType>(link.SourceType));

    /// <summary><c>doc_block</c> has no project column, so only its live page bounds which project a block id belongs to.</summary>
    private Task<bool> IsOnLivePageAsync(Guid projectId, Guid pageId, Guid blockId, CancellationToken cancellationToken) =>
        db.Set<DocBlockRow>().AnyAsync(
            block => block.Id == blockId
                && block.PageId == pageId
                && db.Set<DocPageRow>().Any(page => page.Id == pageId && page.ProjectId == projectId && page.DeletedAt == null),
            cancellationToken);

    /// <summary>The link <paramref name="linkId"/> into a block of this live page, tracked; null when there is none.</summary>
    private Task<DocLinkRow?> InPageAsync(Guid projectId, Guid pageId, Guid linkId, CancellationToken cancellationToken) =>
        db.Set<DocLinkRow>().SingleOrDefaultAsync(
            link => link.Id == linkId
                && db.Set<DocBlockRow>().Any(block => block.Id == link.TargetBlockId && block.PageId == pageId)
                && db.Set<DocPageRow>().Any(page => page.Id == pageId && page.ProjectId == projectId && page.DeletedAt == null),
            cancellationToken);

    private Task<DocLinkRow?> ExistingAsync(Guid blockId, string sourceType, Guid sourceId, CancellationToken cancellationToken) =>
        db.Set<DocLinkRow>().AsNoTracking().FirstOrDefaultAsync(
            link => link.TargetBlockId == blockId && link.SourceType == sourceType && link.SourceId == sourceId, cancellationToken);

    /// <summary>The link, its audit row and the event, added to the unit of work; the caller saves.</summary>
    private async Task<DocLinkRow> StageAsync(
        Guid projectId,
        CatalogueRef source,
        string sourceType,
        Guid blockId,
        string relationship,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var link = DocLinkRow.ToBlock(ids.NewId(), companyId, sourceType, source.Id, blockId, relationship, actorId, now);
        db.Add(link);
        audit.Add(link, projectId, actorId, LinkAudit.Created, Changes(link, source), now);
        await outbox.RecordCoalescedAsync(OutboxEvents.DocLinksChanged, cancellationToken);
        return link;
    }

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
}
