namespace Tcms.Execution.Ingestion;

/// <summary>
/// A posted report as the caller sent it — the Java <c>IngestionRequest</c>. Every member nullable and the format a string, so
/// an absent or unknown one is a field error and not a bind failure.
/// </summary>
internal sealed record IngestionBody(
    string? Format,
    string? Report,
    Guid? RunId,
    string? RunName,
    Guid? ConfigurationId,
    string? ReleaseVersion,
    string? BuildNumber,
    string? CommitSha,
    string? Branch);
