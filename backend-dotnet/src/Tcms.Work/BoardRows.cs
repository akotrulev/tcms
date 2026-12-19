using Tcms.Http.Contract;

namespace Tcms.Work;

/// <summary>Everything read for one board, over projects the caller has already passed the gate for.</summary>
internal sealed record BoardRows
{
    /// <summary>Each gated project's display key, by id.</summary>
    public required IReadOnlyDictionary<Guid, string> ProjectKeys { get; init; }

    public required IReadOnlyList<AssignedIssue> Issues { get; init; }

    public required IReadOnlyList<LegalMove> Moves { get; init; }

    public required IReadOnlyList<AssignedExecution> Executions { get; init; }

    public required IReadOnlyList<FlaggedCase> Flagged { get; init; }

    public required IReadOnlyList<PendingReview> Reviews { get; init; }

    public required IReadOnlyList<QuarantinedCase> Quarantined { get; init; }

    public required IReadOnlyDictionary<Guid, UserRef> People { get; init; }

    /// <summary>The caller's own annotations, by card kind and source id.</summary>
    public required IReadOnlyDictionary<(string Kind, Guid SourceId), CardAnnotation> Annotations { get; init; }

    /// <summary>The projects where closing an issue takes a second person (D33).</summary>
    public required IReadOnlySet<Guid> CloseGuarded { get; init; }
}
