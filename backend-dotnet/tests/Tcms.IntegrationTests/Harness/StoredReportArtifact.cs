namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>report_artifact</c> row as stored (plan 031 Q3).</summary>
public sealed record StoredReportArtifact(
    Guid Id, string Format, string StorageKey, string FilterSnapshot, DateTimeOffset? DataWatermark, Guid? GeneratedBy);
