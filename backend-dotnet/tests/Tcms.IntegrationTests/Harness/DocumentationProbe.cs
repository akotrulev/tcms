namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the documentation tests read back past the API (plan 029 Q1, Q2): pages, blocks, versions, links, page attachments, artifacts,
/// their files and audit changes, as <c>tcms_owner</c> inside one transaction with the company set, so row-level security bounds every read.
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

    /// <summary>How many register entries the company holds, in every project and at both scopes.</summary>
    public Task<long> ArtifactCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM artifact", cancellationToken);

    /// <summary>How many <c>attachment</c> rows an artifact owns, orphans included.</summary>
    public Task<long> ArtifactAttachmentCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM attachment WHERE owner_type = 'ARTIFACT'", cancellationToken);

    /// <summary>The file an artifact holds; an artifact with no <c>attachment_id</c> is a failure, not a null.</summary>
    public async Task<StoredArtifactFile> ArtifactFileAsync(Guid companyId, Guid artifactId, CancellationToken cancellationToken)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        var rows = await transaction.QueryAsync(
            """
            SELECT f.id, f.owner_type, f.owner_id, f.storage_key
              FROM artifact a JOIN attachment f ON f.id = a.attachment_id
             WHERE a.id = @id
            """,
            reader => new StoredArtifactFile(reader.GetGuid(0), reader.GetString(1), reader.GetGuid(2), reader.GetString(3)),
            cancellationToken,
            ("id", artifactId));
        return rows.Count == 1 ? rows[0] : throw new InvalidOperationException($"artifact {artifactId} holds no file");
    }

    /// <summary>Every link the company holds, oldest first.</summary>
    public async Task<IReadOnlyList<StoredDocLink>> DocLinksAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(
            """
            SELECT source_id, target_kind, target_block_id, external_repo, external_path, external_line_start, external_line_end,
                   external_commit_sha, external_url, relationship, updated_at, updated_by
              FROM doc_link ORDER BY created_at, id
            """,
            reader => new StoredDocLink(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetGuid(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetInt32(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.GetString(9),
                reader.IsDBNull(10) ? null : reader.GetFieldValue<DateTimeOffset>(10),
                reader.IsDBNull(11) ? null : reader.GetGuid(11)),
            cancellationToken);
    }

    /// <summary>The issue links <c>case_doc_link</c> mirrors for one case.</summary>
    public async Task<IReadOnlyList<MirroredIssue>> MirroredIssuesAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(
            """
            SELECT external_provider, external_host, external_issue_id, stale
              FROM case_doc_link WHERE case_id = @case AND target_kind = 'EXTERNAL_ISSUE'
            """,
            reader => new MirroredIssue(
                reader.IsDBNull(0) ? null : reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetBoolean(3)),
            cancellationToken,
            ("case", caseId));
    }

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

    private async Task<long> CountAsync(Guid companyId, string sql, CancellationToken cancellationToken)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return (await transaction.QueryAsync(sql, reader => reader.GetInt64(0), cancellationToken)).Single();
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
