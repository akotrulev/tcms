namespace Tcms.IntegrationTests.Harness;

/// <summary>A finished report: the <c>report_job</c> a caller pins it by, and the <c>report_artifact</c> the register keeps.</summary>
public sealed record SeededReport(Guid JobId, Guid ReportArtifactId);
