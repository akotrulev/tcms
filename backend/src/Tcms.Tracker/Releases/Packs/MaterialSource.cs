namespace Tcms.Tracker.Releases.Packs;

/// <summary>What of an issue an entry is written from, as <see cref="MaterialVersion"/> hashes it (plan 044 §2).</summary>
/// <param name="Criteria">The acceptance criteria's texts; ticking one off changes nothing a writer wrote.</param>
/// <param name="FailedVerdictId">The newest failed verdict on the issue, in any release, or null.</param>
internal sealed record MaterialSource(
    string Title,
    string? Description,
    IReadOnlyList<string> Criteria,
    IReadOnlyList<MaterialComment> Comments,
    IReadOnlyList<MaterialTask> Tasks,
    IReadOnlyList<string?> Excerpts,
    Guid? FailedVerdictId);
