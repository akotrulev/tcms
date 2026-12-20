namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the plan 035 tests write past the API: an expiry or a creation instant moved on one row, so a test crosses a boundary
/// without moving the shared clock.
/// </summary>
public sealed partial class Seed
{
    public Task UploadLinksExpireAtAsync(Guid companyId, DateTimeOffset expiresAt, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE upload_link SET expires_at = @expires WHERE company_id = @company",
            cancellationToken,
            ("expires", expiresAt),
            ("company", companyId));

    public Task AttachmentCreatedAtAsync(
        Guid companyId, Guid attachmentId, DateTimeOffset createdAt, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE attachment SET created_at = @created WHERE id = @id",
            cancellationToken,
            ("created", createdAt),
            ("id", attachmentId));

    public Task CommentCreatedAtAsync(Guid companyId, Guid commentId, DateTimeOffset createdAt, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE issue_comment SET created_at = @created WHERE id = @id",
            cancellationToken,
            ("created", createdAt),
            ("id", commentId));

    /// <summary>Removes every grant <paramref name="userId"/> holds on <paramref name="projectId"/>.</summary>
    public Task RevokeProjectGrantsAsync(Guid companyId, Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "DELETE FROM role_assignment WHERE user_id = @user AND project_id = @project",
            cancellationToken,
            ("user", userId),
            ("project", projectId));
}
