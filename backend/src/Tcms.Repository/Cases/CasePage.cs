using Tcms.Http.Contract;

namespace Tcms.Repository.Cases;

/// <summary>A page of a project's cases: <c>PageMeta</c>, the summaries and the facet counts. An inline contract schema, so not generated.</summary>
internal sealed record CasePage(
    IReadOnlyList<TestCaseSummary> Items, int Page, int Size, int Total, IReadOnlyList<Facet> Facets);
