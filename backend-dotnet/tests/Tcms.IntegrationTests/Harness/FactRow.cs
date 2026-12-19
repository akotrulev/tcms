namespace Tcms.IntegrationTests.Harness;

/// <summary>One <c>execution_fact</c> row as stored; <c>suite_path</c> as its text.</summary>
public sealed record FactRow(
    Guid ProjectId,
    Guid RunId,
    Guid? PlanId,
    Guid? SuiteId,
    string? SuitePath,
    Guid? ConfigurationId,
    string StatusKind,
    bool CountsAsPass,
    string AutomationStatus,
    string Source,
    long? DurationMs,
    DateTimeOffset? ExecutedAt,
    Guid? TestTypeId,
    Guid? TestLevelId,
    IReadOnlyList<Guid> FeatureIds);
