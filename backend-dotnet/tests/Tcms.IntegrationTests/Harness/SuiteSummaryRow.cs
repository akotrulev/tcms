namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>suite_run_summary</c> row as stored.</summary>
public sealed record SuiteSummaryRow(
    int? SuiteVersionNo, int Passed, int Failed, int Blocked, int Skipped, int NotRun, int Total, DateTimeOffset UpdatedAt);
