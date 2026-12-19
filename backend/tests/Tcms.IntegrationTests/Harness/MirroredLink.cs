namespace Tcms.IntegrationTests.Harness;

/// <summary>One row of <c>case_doc_link</c>, the mirror <c>TestCase.relatedDocuments</c> is served from; a page and block are null on an external link.</summary>
public sealed record MirroredLink(
    Guid Id,
    string TargetKind,
    string Relationship,
    Guid? PageId,
    string? PageKey,
    string? PageTitle,
    Guid? BlockId,
    string? BlockExcerpt,
    string? ExternalRepo,
    string? ExternalPath,
    int? ExternalLineStart,
    int? ExternalLineEnd,
    string? ExternalCommitSha,
    string? ExternalUrl,
    bool Stale);
