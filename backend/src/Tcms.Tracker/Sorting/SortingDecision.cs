using Tcms.Http.Contract;

namespace Tcms.Tracker.Sorting;

/// <summary>What one answer may write on one issue. A null value leaves its field alone.</summary>
internal sealed record SortingDecision(
    Guid? AreaId,
    Guid? AudienceId,
    Guid? StackId,
    string? Summary,
    string? ProposedArea,
    IReadOnlyList<SortingField> Set,
    IReadOnlyList<SortingSkip> Skipped)
{
    public bool WritesAnything => Set.Count > 0 || ProposedArea is not null;
}
