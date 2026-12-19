namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the documentation tests read back past the API (plan 029 Q1): pages, blocks, versions, links, page attachments and audit
/// changes, as <c>tcms_owner</c> inside one transaction with the company set, so row-level security bounds every read.
/// </summary>
public sealed class DocumentationProbe(string ownerConnectionString)
{
    public Task<long> LivePageCountAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM doc_page WHERE project_id = @id AND deleted_at IS NULL", projectId, cancellationToken);

    public Task<long> SpaceCountAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM doc_space WHERE project_id = @id", projectId, cancellationToken);

    public Task<string?> StatusOfAsync(Guid companyId, Guid pageId, CancellationToken cancellationToken) =>
        TextAsync(companyId, "SELECT status FROM doc_page WHERE id = @id", pageId, cancellationToken);

    /// <summary>The page's <c>ltree</c> path as text.</summary>
    public Task<string?> PathOfAsync(Guid companyId, Guid pageId, CancellationToken cancellationToken) =>
        TextAsync(companyId, "SELECT CAST(path AS text) FROM doc_page WHERE id = @id", pageId, cancellationToken);

    /// <summary>When the page was soft-deleted; null while it is live.</summary>
    public Task<string?> DeletedAtOfAsync(Guid companyId, Guid pageId, CancellationToken cancellationToken) =>
        TextAsync(companyId, "SELECT CAST(deleted_at AS text) FROM doc_page WHERE id = @id", pageId, cancellationToken);

    /// <summary>The plan the page row says it documents; null when none.</summary>
    public async Task<Guid?> SubjectOfAsync(Guid companyId, Guid pageId, CancellationToken cancellationToken)
    {
        var subject = await TextAsync(companyId, "SELECT CAST(subject_id AS text) FROM doc_page WHERE id = @id", pageId, cancellationToken);
        return subject is null ? null : Guid.Parse(subject);
    }

    public Task<long> LivePagesForPlanAsync(Guid companyId, Guid planId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(
            companyId,
            "SELECT count(*) FROM doc_page WHERE subject_type = 'TEST_PLAN' AND subject_id = @id AND deleted_at IS NULL",
            planId,
            cancellationToken);

    public Task<string?> BlockTextAsync(Guid companyId, Guid blockId, CancellationToken cancellationToken) =>
        TextAsync(companyId, "SELECT content ->> 'text' FROM doc_block WHERE id = @id", blockId, cancellationToken);

    /// <summary>The ids of the page's blocks in position order.</summary>
    public Task<IReadOnlyList<Guid>> BlockIdsAsync(Guid companyId, Guid pageId, CancellationToken cancellationToken) =>
        ListAsync<Guid>(companyId, "SELECT id FROM doc_block WHERE page_id = @id ORDER BY position", pageId, cancellationToken);

    public Task<Guid> PageIdOfBlockAsync(Guid companyId, Guid blockId, CancellationToken cancellationToken) =>
        ScalarAsync<Guid>(companyId, "SELECT page_id FROM doc_block WHERE id = @id", blockId, cancellationToken);

    /// <summary>The latest version's snapshot as Postgres renders the <c>jsonb</c>.</summary>
    public Task<string?> LatestSnapshotAsync(Guid companyId, Guid pageId, CancellationToken cancellationToken) =>
        TextAsync(
            companyId,
            "SELECT CAST(snapshot AS text) FROM doc_page_version WHERE page_id = @id ORDER BY version_no DESC LIMIT 1",
            pageId,
            cancellationToken);

    public Task<IReadOnlyList<int>> VersionNumbersAsync(Guid companyId, Guid pageId, CancellationToken cancellationToken) =>
        ListAsync<int>(companyId, "SELECT version_no FROM doc_page_version WHERE page_id = @id ORDER BY version_no", pageId, cancellationToken);

    public Task<long> LinkCountAsync(Guid companyId, Guid blockId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM doc_link WHERE target_block_id = @id", blockId, cancellationToken);

    public Task<long> AttachmentCountAsync(Guid companyId, Guid pageId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM attachment WHERE owner_type = 'DOC_PAGE' AND owner_id = @id", pageId, cancellationToken);

    public async Task<string> StorageKeyAsync(Guid companyId, Guid attachmentId, CancellationToken cancellationToken) =>
        await TextAsync(companyId, "SELECT storage_key FROM attachment WHERE id = @id", attachmentId, cancellationToken)
        ?? throw new InvalidOperationException($"attachment {attachmentId} has no row");

    /// <summary>The <c>changes</c> of every audit row of one action, as Postgres renders them, one per line.</summary>
    public async Task<string> AuditChangesAsync(Guid companyId, string action, CancellationToken cancellationToken)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        var changes = await transaction.QueryAsync(
            "SELECT CAST(changes AS text) FROM audit_event WHERE action = @action",
            reader => reader.GetString(0),
            cancellationToken,
            ("action", action));
        return string.Join('\n', changes);
    }

    private async Task<T> ScalarAsync<T>(Guid companyId, string sql, Guid id, CancellationToken cancellationToken) =>
        (await ListAsync<T>(companyId, sql, id, cancellationToken)).Single();

    /// <summary>One text column of the one row <paramref name="id"/> names; a row that is not there is a failure, not a null.</summary>
    private async Task<string?> TextAsync(Guid companyId, string sql, Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        var rows = await transaction.QueryAsync(
            sql, reader => reader.IsDBNull(0) ? null : reader.GetString(0), cancellationToken, ("id", id));
        return rows.Single();
    }

    private async Task<IReadOnlyList<T>> ListAsync<T>(Guid companyId, string sql, Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(sql, reader => reader.GetFieldValue<T>(0), cancellationToken, ("id", id));
    }
}
