namespace Tcms.IntegrationTests.Harness;

/// <summary>The rows the operator-verb and export tests stage past the verbs (plan 026 Q7).</summary>
public sealed partial class Seed
{
    /// <summary>The Java <c>AppUser.activate</c>: ACTIVE with a password, as accepting an invitation leaves the account.</summary>
    public Task ActivateAccountAsync(Guid userId, string password, CancellationToken cancellationToken) =>
        ExecuteAsync(
            "UPDATE app_user SET status = 'ACTIVE', password_hash = @hash, updated_at = now() WHERE id = @id",
            cancellationToken,
            ("hash", "{bcrypt}" + BCrypt.Net.BCrypt.HashPassword(password, workFactor: 4)),
            ("id", userId));

    /// <summary>
    /// Gives every member of <paramref name="companyId"/> the stored digest <paramref name="digest"/> — an invited
    /// administrator has none, and the export's redaction needs a real one to search the archive for.
    /// </summary>
    public Task MemberPasswordDigestAsync(Guid companyId, string digest, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE app_user SET password_hash = @digest WHERE id IN (SELECT user_id FROM company_membership WHERE company_id = @company)",
            cancellationToken,
            ("digest", digest),
            ("company", companyId));

    /// <summary>
    /// An <c>attachment</c> row naming <paramref name="storageKey"/> in the evidence root — written directly rather
    /// than through evidence upload, which needs a plan, a run, a case and an execution first (the Java test's reason).
    /// </summary>
    public Task AttachmentAsync(
        Guid companyId, Guid attachmentId, Guid ownerId, string storageKey, long sizeBytes, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO attachment (id, company_id, project_id, owner_type, owner_id, storage_key, filename, content_type, size_bytes)
            VALUES (@id, @company, (SELECT id FROM project ORDER BY created_at, id LIMIT 1), 'EXECUTION', @owner, @key, 'screenshot.png', 'image/png', @size)
            """,
            cancellationToken,
            ("id", attachmentId),
            ("company", companyId),
            ("owner", ownerId),
            ("key", storageKey),
            ("size", sizeBytes));

    /// <summary>A Slack channel on <paramref name="projectId"/> with <paramref name="secret"/> as its ciphertext and a masked hint.</summary>
    public async Task<Guid> NotificationChannelAsync(
        Guid companyId, Guid projectId, byte[] secret, string secretHint, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO notification_channel
              (id, company_id, project_id, kind, name, enabled, config, secret, secret_hint, created_at, updated_at)
            VALUES (@id, @company, @project, 'SLACK', 'Releases', true, '{}'::jsonb, @secret, @hint, now(), now())
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("secret", secret),
            ("hint", secretHint));
        return id;
    }

    /// <summary>A <c>company</c> row at <paramref name="slug"/> and nothing else — a company that was never provisioned.</summary>
    public async Task<Guid> BareCompanyAsync(string slug, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await ExecuteAsync(
            "INSERT INTO company (id, slug, display_name) VALUES (@id, @slug, @name)",
            cancellationToken,
            ("id", id),
            ("slug", slug),
            ("name", $"{slug} Ltd"));
        return id;
    }
}
