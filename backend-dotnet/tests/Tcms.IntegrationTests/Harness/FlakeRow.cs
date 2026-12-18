namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A <c>case_flake</c> row the recompute would have written: the counts, the score as the decimal text stored (null below the
/// evidence floor), and the quarantine decision with the person who made it.
/// </summary>
public sealed record FlakeRow(
    int Executions,
    int Transitions,
    int Alternations,
    string? Score,
    bool Quarantined,
    Guid? Decider,
    string? Reason)
{
    /// <summary>A case quarantined by <paramref name="decider"/> and never scored: no counts, the decision and its reason.</summary>
    public static FlakeRow QuarantinedOnly(Guid decider) =>
        new(0, 0, 0, null, true, decider, "Times out on the shared staging database about once a week");
}
