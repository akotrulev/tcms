using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using static Tcms.Repository.Cases.CaseSearch;

namespace Tcms.Repository.Cases;

/// <summary>
/// One project's cases, filtered, sorted, paged and faceted — the Java <c>CaseService</c>. The gate is the project read gate and
/// nothing here decides whether a caller may see a project: <c>null</c> is a bodiless 404 for an absent project, another
/// company's and an ungranted one alike, and an empty page is the answer when the caller may look and nothing matches (a user
/// who cannot load the page cannot clear the filter that emptied it).
/// </summary>
/// <remarks>
/// A fixed number of queries for any page size, none per row: the suites, the vocabulary, the page and its total, four facet
/// tallies, then tags, classifications, health and people for the page.
/// </remarks>
internal sealed class CaseService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectClassification classification,
    SuiteMembership membership,
    CaseSearch search,
    CaseSummaries summaries,
    ICompanyContext company)
{
    public async Task<CasePage?> SearchAsync(Guid userId, Guid projectId, CaseQuery request, CancellationToken cancellationToken)
    {
        var companyId = company.CompanyId ?? throw new CompanyContextMissingException();
        using var span = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.CaseSearchSpan);
        span?.SetTag(RepositoryTelemetry.SearchScope, "project");
        span?.SetTag(TelemetryAttributes.CompanyId, companyId);
        span?.SetTag(TelemetryAttributes.ProjectId, projectId);
        span?.SetTag(TelemetryAttributes.UserId, userId);
        var page = await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            ? await PageAsync(companyId, projectId, request, cancellationToken)
            : null;
        span?.SetTag(RepositoryTelemetry.Matched, page?.Total);
        return page;
    }

    private async Task<CasePage> PageAsync(Guid companyId, Guid projectId, CaseQuery request, CancellationToken cancellationToken)
    {
        var liveSuites = await LiveSuites.OfProjectAsync(db, projectId, cancellationToken);
        var vocabularies = await classification.VocabularyAsync(projectId, cancellationToken);

        IReadOnlyList<Guid>? memberCaseIds = request.SuiteId is { } suiteId
            ? await membership.CaseIdsInAsync(companyId, projectId, suiteId, cancellationToken)
            : null;
        if (memberCaseIds is { Count: 0 })
        {
            return Empty(request);
        }

        var includeUnfiled = request.SuiteId is null;
        var unfiledOnly = request.Unfiled && includeUnfiled;
        var caseScope = new CaseScope(
            [projectId],
            memberCaseIds,
            unfiledOnly ? [] : [.. liveSuites.Select(suite => suite.Id)],
            includeUnfiled,
            true,
            SubtreeOf(request.FeatureId, DimensionKeys.Feature, vocabularies),
            SubtreeOf(request.TestTypeId, DimensionKeys.TestType, vocabularies),
            SubtreeOf(request.TestLevelId, DimensionKeys.TestLevel, vocabularies));

        var cases = await search.PageAsync(request, caseScope, cancellationToken);
        return new CasePage(
            await summaries.RenderAsync(companyId, cases, liveSuites, vocabularies, cancellationToken),
            request.Page,
            request.Size,
            await search.TotalAsync(request, caseScope, cancellationToken),
            await FacetsAsync(request, caseScope, cancellationToken));
    }

    /// <summary>Facets are present and empty rather than omitted: the shape the SPA's filter bar has least often exercised is the one an absent array would make.</summary>
    private static CasePage Empty(CaseQuery request) =>
        new([], request.Page, request.Size, 0, Facets(new Dictionary<string, int>(), new Dictionary<string, int>(), new Dictionary<string, int>(), new Dictionary<HealthSignal, int>()));

    private async Task<IReadOnlyList<Facet>> FacetsAsync(CaseQuery request, CaseScope caseScope, CancellationToken cancellationToken) =>
        Facets(
            await search.TallyAsync(request, caseScope, FacetColumn.LifecycleStatus, cancellationToken),
            await search.TallyAsync(request, caseScope, FacetColumn.AutomationStatus, cancellationToken),
            await search.TallyAsync(request, caseScope, FacetColumn.Priority, cancellationToken),
            await search.TallyHealthAsync(request, caseScope, cancellationToken));

    /// <summary>
    /// One classification filter's value and its descendants (the contract: "includes descendant features by default"): picking
    /// "Payments" and being shown nothing, because every case sits under a leaf, reads as a broken filter. The id is looked up in
    /// its own dimension only, so a Test Type id given as <c>featureId</c> matches nothing. Null is unfiltered, empty is "named
    /// nothing live" (a retired value, another dimension's, another client's and one that never existed all look alike, which
    /// keeps the parameter from being an oracle).
    /// </summary>
    internal static IReadOnlyList<Guid>? SubtreeOf(Guid? valueId, string dimensionKey, IReadOnlyList<ClassificationDimension> vocabularies)
    {
        if (valueId is not { } root)
        {
            return null;
        }

        var values = vocabularies.Where(dimension => dimension.Key == dimensionKey).SelectMany(dimension => dimension.Values).ToList();
        if (values.All(value => value.Id != root))
        {
            return [];
        }

        var children = values.Where(value => value.ParentId.HasValue).ToLookup(value => value.ParentId.GetValueOrDefault(), value => value.Id);
        var subtree = new List<Guid>();
        var pending = new Queue<Guid>([root]);
        while (pending.TryDequeue(out var next))
        {
            if (subtree.Contains(next))
            {
                continue;
            }

            subtree.Add(next);
            foreach (var child in children[next])
            {
                pending.Enqueue(child);
            }
        }

        return subtree;
    }

    /// <summary>
    /// The four groups in the order the filter bar renders them. Values carry the enum constant as both id and label, because the
    /// SPA labels enum values from its own catalogue; a count of zero is dropped, since a chip offering "0" is a filter that
    /// returns an empty grid.
    /// </summary>
    internal static IReadOnlyList<Facet> Facets(
        IReadOnlyDictionary<string, int> lifecycle,
        IReadOnlyDictionary<string, int> automation,
        IReadOnlyDictionary<string, int> priority,
        IReadOnlyDictionary<HealthSignal, int> health) =>
    [
        FacetOf("lifecycleStatus", "Status", lifecycle.Select(pair => (pair.Key, pair.Value))),
        FacetOf("automationStatus", "Automation", automation.Select(pair => (pair.Key, pair.Value))),
        FacetOf("priority", "Priority", priority.Select(pair => (pair.Key, pair.Value))),
        FacetOf("healthSignal", "Health", HealthSignals.All.Select(entry => (entry.Signal.ToString(), health.GetValueOrDefault(entry.Signal)))),
    ];

    private static Facet FacetOf(string key, string label, IEnumerable<(string Name, int Count)> counts) =>
        new(key, label, [.. counts.Where(entry => entry.Count > 0).Select(entry => new Values(entry.Count, entry.Name, entry.Name))]);
}
