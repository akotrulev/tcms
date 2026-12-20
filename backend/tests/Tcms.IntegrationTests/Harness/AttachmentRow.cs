namespace Tcms.IntegrationTests.Harness;

/// <summary>One <c>attachment</c> row as it is stored (plan 035 Q1).</summary>
public sealed record AttachmentRow(
    Guid Id,
    string OwnerType,
    Guid OwnerId,
    Guid ProjectId,
    string Filename,
    string ContentType,
    long SizeBytes,
    string StorageKey);
