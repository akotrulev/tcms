namespace Tcms.IntegrationTests.Harness;

/// <summary>One <c>doc_link</c> row as stored. <see cref="UpdatedAt"/> and <see cref="UpdatedBy"/> are null until somebody corrects the claim.</summary>
public sealed record StoredDocLink(
    Guid SourceId,
    string TargetKind,
    Guid? TargetBlockId,
    string? ExternalRepo,
    string? ExternalPath,
    int? ExternalLineStart,
    int? ExternalLineEnd,
    string? ExternalCommitSha,
    string? ExternalUrl,
    string Relationship,
    DateTimeOffset? UpdatedAt,
    Guid? UpdatedBy);
