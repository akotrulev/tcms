using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows behind files, comments and upload links, read as <c>tcms_owner</c> with the company set (plan 035 Q1): what no
/// endpoint serves, so a test can tell "refused" from "refused after writing".
/// </summary>
public sealed class MediaProbe(string ownerConnectionString)
{
    private const string Attachments =
        "SELECT id, owner_type, owner_id, project_id, filename, content_type, size_bytes, storage_key FROM attachment";

    public Task<IReadOnlyList<AttachmentRow>> AttachmentsAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(companyId, $"{Attachments} WHERE company_id = @company ORDER BY id", Row, cancellationToken, ("company", companyId));

    /// <summary>The row, or null when it is gone.</summary>
    public async Task<AttachmentRow?> AttachmentAsync(Guid companyId, Guid attachmentId, CancellationToken cancellationToken) =>
        (await QueryAsync(companyId, $"{Attachments} WHERE id = @id", Row, cancellationToken, ("id", attachmentId)))
        .SingleOrDefault();

    public Task<IReadOnlyList<Guid>> UploadLinkIdsAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT id FROM upload_link WHERE company_id = @company",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("company", companyId));

    /// <summary>The digests <c>upload_link_lookup</c> holds for the company's links.</summary>
    public Task<IReadOnlyList<string>> TokenHashesAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT token_hash FROM upload_link_lookup WHERE company_id = @company",
            reader => reader.GetString(0),
            cancellationToken,
            ("company", companyId));

    /// <summary>Everything that would tell somebody outside the request: outbox occurrences and notification deliveries.</summary>
    public async Task<long> NoticeCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            "SELECT (SELECT count(*) FROM outbox WHERE company_id = @company) + (SELECT count(*) FROM notification_delivery WHERE company_id = @company)",
            reader => reader.GetInt64(0),
            cancellationToken,
            ("company", companyId)))[0];

    /// <summary>How many stored comments and audit events still hold <paramref name="text"/>.</summary>
    public async Task<long> RowsHoldingAsync(Guid companyId, string text, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            """
            SELECT (SELECT count(*) FROM issue_comment WHERE body LIKE '%' || @text || '%')
                 + (SELECT count(*) FROM audit_event WHERE changes::text LIKE '%' || @text || '%')
            """,
            reader => reader.GetInt64(0),
            cancellationToken,
            ("text", text)))[0];

    public Task<IReadOnlyList<AuditLine>> AuditAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT id, actor_user_id, project_id, array_to_string(target_ids, ','), coalesce(changes::text, '')
              FROM audit_event WHERE company_id = @company ORDER BY id
            """,
            reader => new AuditLine(
                reader.GetGuid(0),
                reader.IsDBNull(1) ? null : reader.GetGuid(1),
                reader.IsDBNull(2) ? null : reader.GetGuid(2),
                reader.GetString(3),
                reader.GetString(4)),
            cancellationToken,
            ("company", companyId));

    private static AttachmentRow Row(NpgsqlDataReader reader) =>
        new(
            reader.GetGuid(0),
            reader.GetString(1),
            reader.GetGuid(2),
            reader.GetGuid(3),
            reader.GetString(4),
            reader.GetString(5),
            reader.GetInt64(6),
            reader.GetString(7));

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        Guid companyId,
        string sql,
        Func<NpgsqlDataReader, T> read,
        CancellationToken cancellationToken,
        params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(sql, read, cancellationToken, parameters);
    }
}
