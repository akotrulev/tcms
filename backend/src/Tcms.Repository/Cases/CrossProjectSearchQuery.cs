using Tcms.Http.Contract;

namespace Tcms.Repository.Cases;

/// <summary>
/// One cross-project search request, normalized — the Java <c>CrossProjectSearchQuery</c>. Narrower than the list's: no suite,
/// no classification, no health, because those need one project's tree and vocabulary to mean anything.
/// </summary>
internal sealed class CrossProjectSearchQuery
{
    public const int MinQuery = 2;

    public CrossProjectSearchQuery(
        string? q,
        IEnumerable<Guid>? projectIds,
        Guid? ownerId,
        IEnumerable<string>? tags,
        IEnumerable<LifecycleStatus>? lifecycleStatus,
        IEnumerable<AutomationStatus>? automationStatus,
        IEnumerable<Priority>? priority,
        int page,
        int size,
        string? sort)
    {
        Q = Blank(q);
        ProjectIds = [.. (projectIds ?? []).Distinct()];
        OwnerId = ownerId;
        Tags = [.. (tags ?? []).Select(Blank).OfType<string>().Distinct(StringComparer.Ordinal)];
        LifecycleStatus = [.. (lifecycleStatus ?? []).Distinct()];
        AutomationStatus = [.. (automationStatus ?? []).Distinct()];
        Priority = [.. (priority ?? []).Distinct()];
        Page = Math.Max(0, page);
        Size = Math.Clamp(size <= 0 ? CaseQuery.DefaultSize : size, 1, CaseQuery.MaxSize);
        Sort = sort;
    }

    public string? Q { get; }

    public IReadOnlyList<Guid> ProjectIds { get; }

    public Guid? OwnerId { get; }

    public IReadOnlyList<string> Tags { get; }

    public IReadOnlyList<LifecycleStatus> LifecycleStatus { get; }

    public IReadOnlyList<AutomationStatus> AutomationStatus { get; }

    public IReadOnlyList<Priority> Priority { get; }

    public int Page { get; }

    public int Size { get; }

    public string? Sort { get; }

    /// <summary>
    /// Whether the request names anything to look for: text, an owner or a tag. A status or priority is not a bound — "every
    /// APPROVED case in every project I can see" is still company-sized — and a <c>projectId</c> only narrows where to look.
    /// </summary>
    public bool IsBounded => Q is not null || OwnerId is not null || Tags.Count > 0;

    /// <summary>Under two characters, unless it is a case key: <c>TC-4</c> is a whole identifier, where <c>r</c> is a substring of half the company.</summary>
    public bool QueryTooShort => Q is { Length: < MinQuery } text && CaseQuery.KeySeqOf(text) is null;

    public CaseQuery AsCaseQuery() =>
        new(Q, null, null, null, null, null, OwnerId, LifecycleStatus, AutomationStatus, Priority, null, Tags, false, null, Page, Size, Sort);

    private static string? Blank(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
