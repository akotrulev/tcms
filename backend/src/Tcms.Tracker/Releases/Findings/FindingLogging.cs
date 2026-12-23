using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>A log whose shape is judged: <c>checked</c> goes with <c>RETURNED</c> and <c>issueKey</c> with <c>EXISTING</c>.</summary>
internal sealed record FindingLogging(
    int RowVersion,
    FindingOutcome Outcome,
    string? Title,
    Priority? Priority,
    Guid? StackId,
    Guid? AreaId,
    CheckedSurface? Checked,
    Guid? Replaces,
    string? IssueKey);
