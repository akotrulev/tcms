using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Tcms.Documentation.Persistence;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using DocLinkRow = Tcms.Documentation.Persistence.DocLink;

namespace Tcms.Documentation.Links;

/// <summary>
/// A case's links to a range of lines in a repository or to a URL — the Java <c>ExternalLinkService</c>. The gate is
/// <c>project:contribute</c>: such a link renders on the case and on no page, and whoever may edit the thing a link renders on may
/// make it.
/// </summary>
internal sealed partial class ExternalLinkService(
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
    private const string Kind = DocumentationTelemetry.ExternalKind;
    private const string Contribute = "project:contribute";

    public Task<LinkWrite<ExternalLink>> LinkAsync(
        Guid userId, Guid projectId, Guid caseId, ExternalLinkBody body, CancellationToken cancellationToken) =>
        trace.RunAsync(Kind, DocumentationTelemetry.Create, userId, projectId, async () =>
        {
            if (await scope.RefusalAsync<ExternalLink>(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            var errors = Validate(body);
            if (errors.Count > 0)
            {
                return new LinkWrite<ExternalLink>.Invalid(errors);
            }

            if (await CaseAsync(projectId, caseId, cancellationToken) is not { } source)
            {
                return new LinkWrite<ExternalLink>.NotFound();
            }

            // Compared here and not in SQL: four of the identifying columns are nullable, so a whole-file link would not equal itself.
            var proposed = Proposed(body, caseId, userId);
            var already = (await OfCase(caseId).AsNoTracking().ToListAsync(cancellationToken))
                .FirstOrDefault(link => SameTarget(link, proposed));
            if (already is not null)
            {
                return new LinkWrite<ExternalLink>.Existing(View(already));
            }

            db.Add(proposed);
            audit.Add(proposed, projectId, userId, LinkAudit.Created, Changes(proposed, source), time.GetUtcNow());
            await outbox.RecordCoalescedAsync(OutboxEvents.DocLinksChanged, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return new LinkWrite<ExternalLink>.Created(View(proposed));
        });

    public Task<LinkWrite<ExternalLink>> UnlinkAsync(
        Guid userId, Guid projectId, Guid caseId, Guid linkId, CancellationToken cancellationToken) =>
        trace.RunAsync(Kind, DocumentationTelemetry.Delete, userId, projectId, async () =>
        {
            if (await scope.RefusalAsync<ExternalLink>(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            // Scoped to the case: another case's link id is a 404, not a row deleted from under it.
            if (await CaseAsync(projectId, caseId, cancellationToken) is not { } source
                || await OfCase(caseId).SingleOrDefaultAsync(link => link.Id == linkId, cancellationToken) is not { } link)
            {
                return new LinkWrite<ExternalLink>.NotFound();
            }

            db.Remove(link);
            audit.Add(link, projectId, userId, LinkAudit.Deleted, Changes(link, source), time.GetUtcNow());
            await outbox.RecordCoalescedAsync(OutboxEvents.DocLinksChanged, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return new LinkWrite<ExternalLink>.Deleted();
        });

    public Task<LinkWrite<ExternalLink>> RelabelAsync(
        Guid userId, Guid projectId, Guid caseId, Guid linkId, LinkRelabelBody body, CancellationToken cancellationToken) =>
        trace.RunAsync(Kind, DocumentationTelemetry.Relabel, userId, projectId, async () =>
        {
            if (await scope.RefusalAsync<ExternalLink>(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (LinkRelationships.Parse(body.Relationship) is not { } relationship)
            {
                return LinkGate.InvalidRelationship<ExternalLink>();
            }

            // An issue link is left to its own resource: this one's view has no word for its kind.
            if (await CaseAsync(projectId, caseId, cancellationToken) is not { } source
                || await OfCase(caseId).SingleOrDefaultAsync(
                    link => link.Id == linkId && link.TargetKind != DocLinkTargetKinds.ExternalIssue, cancellationToken) is not { } link)
            {
                return new LinkWrite<ExternalLink>.NotFound();
            }

            var now = time.GetUtcNow();
            var changed = link.Relabel(relationship, userId, now);
            if (changed)
            {
                audit.Add(link, projectId, userId, LinkAudit.Relabelled, Changes(link, source), now);
                await outbox.RecordCoalescedAsync(OutboxEvents.DocLinksChanged, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }

            return new LinkWrite<ExternalLink>.Relabelled(View(link), changed);
        });

    /// <summary>Every rule of the endpoint, reported at once; an unknown kind alone, since the other rules depend on it.</summary>
    internal static IReadOnlyDictionary<string, IReadOnlyList<string>> Validate(ExternalLinkBody body)
    {
        var errors = new FieldErrors();
        var kind = Normalise(body.TargetKind);
        if (kind is not (DocLinkTargetKinds.ExternalGit or DocLinkTargetKinds.ExternalUrl))
        {
            errors.Add("targetKind", "Choose what is being linked: EXTERNAL_GIT or EXTERNAL_URL.");
            return errors.ToDictionary();
        }

        if (body.Relationship is not null && LinkRelationships.Parse(body.Relationship) is null)
        {
            errors.Add("relationship", LinkRelationships.Choose);
        }

        if (kind == DocLinkTargetKinds.ExternalGit)
        {
            GitRules(body, errors);
        }
        else
        {
            UrlRules(body, errors);
        }

        return errors.ToDictionary();
    }

    private static void GitRules(ExternalLinkBody body, FieldErrors errors)
    {
        if (string.IsNullOrWhiteSpace(body.Repo))
        {
            errors.Add("repo", "Name the repository, e.g. acme/checkout-service.");
        }

        if (string.IsNullOrWhiteSpace(body.Path))
        {
            errors.Add("path", "Name the file, e.g. src/main/java/Checkout.java.");
        }

        if (string.IsNullOrWhiteSpace(body.CommitSha))
        {
            errors.Add("commitSha", "Pin the commit. Without one these lines point at different code after the next push.");
        }
        else if (!GitObjectName().IsMatch(body.CommitSha.Trim()))
        {
            errors.Add("commitSha", "That is not a commit id — 7 to 40 hexadecimal characters. A branch or tag name moves, which "
                + "is what pinning is against.");
        }

        LineRules(body.LineStart, body.LineEnd, errors);
        if (body.Url is not null)
        {
            errors.Add("url", "A git link has no URL — remove it or link a URL instead.");
        }
    }

    /// <summary>Both null is the whole file; an end without a start is not a range.</summary>
    private static void LineRules(int? start, int? end, FieldErrors errors)
    {
        if (start is null)
        {
            if (end is not null)
            {
                errors.Add("lineStart", "Give the first line of the range, or remove the last.");
            }

            return;
        }

        if (start < 1)
        {
            errors.Add("lineStart", "Line numbers start at 1.");
        }

        if (end < start)
        {
            errors.Add("lineEnd", "The range ends before it begins.");
        }
    }

    private static void UrlRules(ExternalLinkBody body, FieldErrors errors)
    {
        if (LinkUrl.Refusal(body.Url, "Give the address of the document.") is { } refused)
        {
            errors.Add("url", refused);
        }

        (string Field, bool Sent)[] coordinates =
        [
            ("repo", body.Repo is not null),
            ("path", body.Path is not null),
            ("lineStart", body.LineStart is not null),
            ("lineEnd", body.LineEnd is not null),
            ("commitSha", body.CommitSha is not null),
        ];
        foreach (var (field, _) in coordinates.Where(coordinate => coordinate.Sent))
        {
            errors.Add(field, "A URL link has no repository coordinates — choose EXTERNAL_GIT to link lines of code.");
        }
    }

    private static string? Normalise(string? submitted) => submitted?.Trim().ToUpperInvariant();

    /// <summary>An abbreviated sha through a full SHA-1; the same rule as <c>execution</c>'s, spelled here.</summary>
    [GeneratedRegex(@"^[0-9a-fA-F]{7,40}\z", RegexOptions.CultureInvariant)]
    private static partial Regex GitObjectName();

    /// <summary>The same target, line range included: two ranges of one file are two claims.</summary>
    private static bool SameTarget(DocLinkRow link, DocLinkRow proposed) =>
        link.TargetKind == proposed.TargetKind
        && link.ExternalUrl == proposed.ExternalUrl
        && link.ExternalRepo == proposed.ExternalRepo
        && link.ExternalPath == proposed.ExternalPath
        && link.ExternalLineStart == proposed.ExternalLineStart
        && link.ExternalLineEnd == proposed.ExternalLineEnd
        && link.ExternalCommitSha == proposed.ExternalCommitSha;

    private static JsonObject Changes(DocLinkRow link, CatalogueRef source) =>
        new()
        {
            ["sourceType"] = link.SourceType,
            ["sourceKey"] = source.Key,
            ["targetKind"] = link.TargetKind,
            ["target"] = link.TargetKind == DocLinkTargetKinds.ExternalGit
                ? $"{link.ExternalRepo}/{link.ExternalPath}@{link.ExternalCommitSha}"
                : link.ExternalUrl,
            ["relationship"] = link.Relationship,
        };

    private static ExternalLink View(DocLinkRow link) =>
        new(
            externalCommitSha: link.ExternalCommitSha,
            externalLineEnd: link.ExternalLineEnd,
            externalLineStart: link.ExternalLineStart,
            externalPath: link.ExternalPath,
            externalRepo: link.ExternalRepo,
            externalUrl: link.ExternalUrl,
            id: link.Id,
            relationship: ContractEnum.Parse<ExternalLinkRelationship>(link.Relationship),
            targetKind: ContractEnum.Parse<ExternalLinkTargetKind>(link.TargetKind));

    /// <summary>The row a validated body describes; not yet added.</summary>
    private DocLinkRow Proposed(ExternalLinkBody body, Guid caseId, Guid userId)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var relationship = LinkRelationships.Parse(body.Relationship) ?? LinkRelationships.Verifies;
        return Normalise(body.TargetKind) == DocLinkTargetKinds.ExternalGit
            ? DocLinkRow.ToGit(
                ids.NewId(), companyId, LinkSourceTypes.TestCase, caseId, Validated(body.Repo), Validated(body.Path), body.LineStart,
                body.LineEnd, Validated(body.CommitSha), relationship, userId, time.GetUtcNow())
            : DocLinkRow.ToUrl(
                ids.NewId(), companyId, LinkSourceTypes.TestCase, caseId, Validated(body.Url), relationship, userId, time.GetUtcNow());
    }

    private static string Validated(string? member) =>
        member?.Trim() ?? throw new InvalidOperationException("Validation let an absent member of the link's target through.");

    private Task<CatalogueRef?> CaseAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        catalogue.FindAsync(projectId, LinkSourceTypes.TestCase, caseId, cancellationToken);

    /// <summary>The case's links to things outside the documentation, oldest first.</summary>
    private IQueryable<DocLinkRow> OfCase(Guid caseId) =>
        db.Set<DocLinkRow>()
            .Where(link => link.SourceType == LinkSourceTypes.TestCase
                && link.SourceId == caseId
                && link.TargetKind != DocLinkTargetKinds.DocBlock)
            .OrderBy(link => link.CreatedAt)
            .ThenBy(link => link.Id);
}
