using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>The filters and the sort <c>GET /issues</c> offers. An empty id list and a null value each mean "do not filter".</summary>
internal sealed record IssueFilter(
    IssueLevel? Level,
    string? EpicKey,
    string? ParentKey,
    IReadOnlyList<Guid> StatusIds,
    IReadOnlyList<Guid> AssigneeIds,
    bool Unparented,
    bool? AgentEligible,
    string? Sort,
    Guid? ReleaseId,
    bool? Blocked);
