using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>A report as it will be stored: texts trimmed and an empty one absent, each draft once.</summary>
internal sealed record FindingContent(
    string Title,
    FindingKind Kind,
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
    bool StillFails,
    Guid? StackId,
    string? SameAsKey,
    IReadOnlyList<Guid> DraftIds);
