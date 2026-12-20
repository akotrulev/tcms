namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>report_job</c> row as stored (plan 031 Q3).</summary>
public sealed record StoredReportJob(
    Guid ProjectId,
    Guid? DefinitionId,
    string Status,
    string Parameters,
    int Attempts,
    Guid? RequestedBy,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    Guid? ArtifactId,
    Guid? ModelArtifactId,
    string? Error);
