namespace Tcms.Execution.Statistics;

/// <summary>One suite's pre-aggregated counts for one run, and when they were written.</summary>
internal sealed record SuiteRunRow(
    Guid RunId,
    Guid ConfigurationId,
    int SuiteVersionNo,
    int Passed,
    int Failed,
    int Blocked,
    int Skipped,
    int NotRun,
    int Total,
    DateTime? LastExecutedAt,
    DateTime UpdatedAt);
