using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>
/// <c>FindingInput</c> and <c>FindingUpdate</c> as bound: every member nullable, so a missing one is a field error and not a
/// default. A create reads <c>runId</c>, an update <c>rowVersion</c>.
/// </summary>
internal sealed record FindingReportBody(
    string? Title,
    FindingKind? Kind,
    Priority? Severity,
    string? Steps,
    string? Expected,
    string? DecidedBy,
    string? Actual,
    string? Environment,
    string? Build,
    string? Account,
    string? NoFileReason,
    string? FoundInKey,
    Guid? TestId,
    bool? StillFails,
    Guid? StackId,
    string? SameAsKey,
    IReadOnlyList<Guid>? DraftIds,
    Guid? RunId,
    int? RowVersion);
