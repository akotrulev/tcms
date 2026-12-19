using Tcms.Http.Contract;

namespace Tcms.Repository.Cases;

/// <summary>A page of the cross-project case search: <c>PageMeta</c> and its hits. An inline contract schema, so not generated.</summary>
internal sealed record CaseSearchPage(IReadOnlyList<CaseSearchHit> Items, int Page, int Size, int Total);
