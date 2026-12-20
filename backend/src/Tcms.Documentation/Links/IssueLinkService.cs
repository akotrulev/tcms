using Microsoft.EntityFrameworkCore;
using Tcms.Documentation.Persistence;
using Tcms.Http;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using IssueLinkView = Tcms.Http.Contract.IssueLink;

namespace Tcms.Documentation.Links;

/// <summary>
/// A case's links to issues in somebody else's tracker — the Java <c>IssueLinkService</c>. An annotation, not a traceability edge:
/// no title, key or status is stored, the provider and host are the binding's and never the caller's, and the binding id is not
/// stored at all, so deleting a binding degrades a chip instead of destroying a record.
/// </summary>
internal sealed class IssueLinkService(
    TcmsDbContext db,
    ProjectScope scope,
    CatalogueFacts catalogue,
    ITrackerBindingDirectory bindings,
    IPeopleDirectory people,
    LinkTrace trace,
    IOutbox outbox,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Kind = DocumentationTelemetry.IssueKind;
    private const string Read = "project:read";
    private const string Contribute = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The case's issue links, oldest first; a refusal in place of the list.</summary>
    public async Task<(LinkWrite<IssueLinkView>? Refused, IReadOnlyList<IssueLinkView> Links)> ListAsync(
        Guid userId, Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        if (await scope.RefusalAsync<IssueLinkView>(userId, projectId, Read, cancellationToken) is { } refused)
        {
            return (refused, []);
        }

        if (await CaseAsync(projectId, caseId, cancellationToken) is null)
        {
            return (new LinkWrite<IssueLinkView>.NotFound(), []);
        }

        var rows = await OfCase(caseId).AsNoTracking().OrderBy(link => link.CreatedAt).ThenBy(link => link.Id)
            .ToListAsync(cancellationToken);
        return (null, await ViewsAsync(projectId, rows, cancellationToken));
    }

    public Task<LinkWrite<IssueLinkView>> LinkAsync(
        Guid userId, Guid projectId, Guid caseId, IssueLinkBody body, CancellationToken cancellationToken) =>
        trace.RunAsync(Kind, DocumentationTelemetry.Create, userId, projectId, async () =>
        {
            if (await scope.RefusalAsync<IssueLinkView>(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (await CaseAsync(projectId, caseId, cancellationToken) is null)
            {
                return new LinkWrite<IssueLinkView>.NotFound();
            }

            var issueId = body.IssueId?.Trim();
            var urlRefusal = LinkUrl.Refusal(body.Url, "Give the address of the issue.");
            if (body.BindingId is not { } bindingId || string.IsNullOrEmpty(issueId) || urlRefusal is not null || body.Url is not { } url)
            {
                return new LinkWrite<IssueLinkView>.Invalid(InputErrors(body.BindingId, issueId, urlRefusal));
            }

            // A field error and not a 404: the case and the project resolved, so the form has somewhere to put it.
            if (await bindings.ResolveAsync(projectId, bindingId, cancellationToken) is not { } target)
            {
                return new LinkWrite<IssueLinkView>.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["bindingId"] = ["That tracker connection is not set up on this project."],
                });
            }

            // Identity is (provider, host, id): one id on two hosts is two issues.
            var linked = await OfCase(caseId).AnyAsync(
                link => link.ExternalProvider == target.Provider && link.ExternalHost == target.Host && link.ExternalIssueId == issueId,
                cancellationToken);
            if (linked)
            {
                return new LinkWrite<IssueLinkView>.Duplicate();
            }

            var link = DocLink.ToIssue(
                ids.NewId(), CompanyId, LinkSourceTypes.TestCase, caseId, target.Provider, target.Host, issueId, url.Trim(),
                LinkRelationships.References, userId, time.GetUtcNow());
            db.Add(link);
            await outbox.RecordCoalescedAsync(OutboxEvents.DocLinksChanged, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            var views = await ViewsAsync(projectId, [link], cancellationToken);
            return new LinkWrite<IssueLinkView>.Created(views[0]);
        });

    /// <summary>Removes the annotation and nothing in the tracker.</summary>
    public Task<LinkWrite<IssueLinkView>> UnlinkAsync(
        Guid userId, Guid projectId, Guid caseId, Guid linkId, CancellationToken cancellationToken) =>
        trace.RunAsync<LinkWrite<IssueLinkView>>(Kind, DocumentationTelemetry.Delete, userId, projectId, async () =>
        {
            if (await scope.RefusalAsync<IssueLinkView>(userId, projectId, Contribute, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (await CaseAsync(projectId, caseId, cancellationToken) is null
                || await OfCase(caseId).SingleOrDefaultAsync(link => link.Id == linkId, cancellationToken) is not { } found)
            {
                return new LinkWrite<IssueLinkView>.NotFound();
            }

            db.Remove(found);
            await outbox.RecordCoalescedAsync(OutboxEvents.DocLinksChanged, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return new LinkWrite<IssueLinkView>.Deleted();
        });

    internal static Dictionary<string, IReadOnlyList<string>> InputErrors(Guid? bindingId, string? issueId, string? urlRefusal)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (bindingId is null)
        {
            errors["bindingId"] = ["Choose which tracker this issue is in."];
        }

        if (string.IsNullOrEmpty(issueId))
        {
            errors["issueId"] = ["Give the issue's id in the tracker."];
        }

        if (urlRefusal is not null)
        {
            errors["url"] = [urlRefusal];
        }

        return errors;
    }

    private Task<CatalogueRef?> CaseAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        catalogue.FindAsync(projectId, LinkSourceTypes.TestCase, caseId, cancellationToken);

    private IQueryable<DocLink> OfCase(Guid caseId) =>
        db.Set<DocLink>().Where(link => link.SourceType == LinkSourceTypes.TestCase
            && link.SourceId == caseId
            && link.TargetKind == DocLinkTargetKinds.ExternalIssue);

    /// <summary>
    /// Each row's binding is resolved as it is read, by (provider, host) against the project's bindings now: a deleted binding
    /// leaves the row and answers no <c>bindingId</c>, though the contract calls the member required.
    /// </summary>
    private async Task<IReadOnlyList<IssueLinkView>> ViewsAsync(
        Guid projectId, IReadOnlyList<DocLink> rows, CancellationToken cancellationToken)
    {
        var authors = await people.ResolveAsync(
            CompanyId, [.. rows.Select(row => row.CreatedBy).OfType<Guid>().Distinct()], cancellationToken);
        var hosts = new Dictionary<(string Provider, string Host), Guid?>();
        var views = new List<IssueLinkView>(rows.Count);
        foreach (var row in rows)
        {
            // ck_doc_link_target makes the host, the id and the url of an issue link not null; the provider has no such check.
            var key = (Provider: row.ExternalProvider ?? string.Empty, Host: row.ExternalHost ?? string.Empty);
            if (!hosts.TryGetValue(key, out var bindingId))
            {
                bindingId = (await bindings.ForHostAsync(projectId, key.Provider, key.Host, cancellationToken))?.BindingId;
                hosts[key] = bindingId;
            }

            views.Add(new IssueLinkView(
                bindingId: bindingId,
                createdAt: Instant.Of(row.CreatedAt),
                createdBy: row.CreatedBy is { } author ? authors.GetValueOrDefault(author) : null,
                host: key.Host,
                id: row.Id,
                issueId: row.ExternalIssueId ?? string.Empty,
                provider: key.Provider,
                url: row.ExternalUrl ?? string.Empty));
        }

        return views;
    }
}
