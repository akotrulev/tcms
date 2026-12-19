namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>case_flake</c> row as stored: the derived half and the authored quarantine.</summary>
public sealed record FlakeStateRow(
    int Executions,
    int Transitions,
    int Alternations,
    int Cells,
    decimal? Score,
    DateTimeOffset? LastAlternationAt,
    DateTimeOffset? ComputedAt,
    bool Quarantined,
    string? QuarantineReason);
