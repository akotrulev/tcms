namespace Tcms.IntegrationTests.Harness;

/// <summary>An uploaded artifact's <c>attachment</c> row, reached through <c>artifact.attachment_id</c>, and the owner that row names back.</summary>
public sealed record StoredArtifactFile(Guid AttachmentId, string OwnerType, Guid OwnerId, string StorageKey);
