using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Findings;

/// <summary><c>FindingLog</c> as bound: every member nullable, so a missing one is a field error and not a default.</summary>
internal sealed record FindingLogBody(
    int? RowVersion,
    FindingOutcome? Outcome,
    string? Title,
    Priority? Priority,
    Guid? StackId,
    Guid? AreaId,
    FindingLogChecked? Checked,
    Guid? Replaces,
    string? IssueKey);
