namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One <c>test_execution</c> row as the reporting tests seed it (plan 031 Q1): the run and case, the project status it was
/// recorded in by name (null: planned, nothing recorded), when, how long it took and the case version it ran.
/// </summary>
public sealed record ResultRow(Guid RunId, Guid CaseId, string? Status, DateTimeOffset? ExecutedAt)
{
    public long? DurationMs { get; init; }

    /// <summary>Who recorded it; null for a result nobody typed.</summary>
    public Guid? ExecutedBy { get; init; }

    public int VersionNo { get; init; } = 1;
}
