namespace Tcms.Tracker.Releases.Findings;

/// <summary><c>listFindings</c>' query, as sent. Filters combine.</summary>
internal sealed record FindingListFilter(
    Guid? ReleaseId,
    Guid? AreaId,
    bool? NoArea,
    string? Status,
    string? Kind,
    Guid? OwnerId,
    bool? Unowned,
    Guid? StackId,
    string? IssueKey,
    int? Page,
    int? Size);
