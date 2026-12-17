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
    string? Reason);
