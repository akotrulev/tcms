namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One <c>test_case_version</c> row as the version tests seed it (plan 027 Q4): the number, who wrote it (null: nobody recorded; a
/// guid naming no account is a state the schema permits, there is no foreign key), the change comment, whether a run pinned it, and
/// when it was written.
/// </summary>
public sealed record VersionRow(int VersionNo, Guid? CreatedBy, string? ChangeComment, bool Pinned, DateTimeOffset CreatedAt);

/// <summary>
/// The rows the case lifecycle tests write past the API (plan 027 Q4): versions the writer cannot currently produce (a null author,
/// a pinned row, a history that starts at v2), an automation status changed behind a case's back, and an attachment row whose
/// bytes were never stored.
/// </summary>
public sealed partial class Seed
{
    /// <summary>An id no account carries: what a <c>created_by</c> with no foreign key can name.</summary>
    public Guid NewId() => ids.NewId();

    /// <summary>One version of <paramref name="caseId"/>, its snapshot a one-member document naming the version.</summary>
    public Task CaseVersionAsync(Guid companyId, Guid caseId, VersionRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        return InCompanyAsync(
            companyId,
            """
            INSERT INTO test_case_version
                (id, company_id, case_id, version_no, snapshot, content_hash, change_comment, pinned, created_at, created_by)
            VALUES (@id, @company, @case, @no, CAST(@snapshot AS jsonb), @hash, CAST(@comment AS text), @pinned, @at, CAST(@by AS uuid))
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("case", caseId),
            ("no", row.VersionNo),
            ("snapshot", $"{{\"title\":\"What the case said at v{row.VersionNo}\"}}"),
            ("hash", $"hash-{caseId:N}-{row.VersionNo}"),
            ("comment", (object?)row.ChangeComment ?? DBNull.Value),
            ("pinned", row.Pinned),
            ("at", row.CreatedAt),
            ("by", (object?)row.CreatedBy ?? DBNull.Value));
    }

    /// <summary>
    /// <paramref name="caseId"/> in automation status <paramref name="status"/> with no key and <paramref name="reason"/> as its
    /// reason — what <c>ck_not_automatable_reason</c> demands of <c>NOT_AUTOMATABLE</c> and forbids of the rest.
    /// </summary>
    public Task CaseAutomationAsync(Guid companyId, Guid caseId, string status, string? reason, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            UPDATE test_case SET automation_status = @status, automation_key = NULL, not_automatable_reason = CAST(@reason AS text)
             WHERE id = @case
            """,
            cancellationToken,
            ("company", companyId),
            ("case", caseId),
            ("status", status),
            ("reason", (object?)reason ?? DBNull.Value));

    /// <summary><paramref name="caseId"/> approved, without a review: what a sign-off leaves on the row.</summary>
    public Task CaseApprovedAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_case SET lifecycle_status = 'APPROVED' WHERE id = @case",
            cancellationToken,
            ("case", caseId));

    /// <summary>
    /// A file row on <paramref name="caseId"/> whose bytes are not in any store: <c>CaseAttachmentService</c>'s write order leaves
    /// exactly this behind when a delete removes the bytes and dies before the row. The Java test deleted the stored bytes through
    /// its in-process store; a row over a key nothing ever stored is the same state, reachable from outside the process.
    /// </summary>
    public async Task<Guid> OrphanAttachmentAsync(
        Guid companyId, Guid caseId, string filename, string storageKey, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO attachment (id, company_id, project_id, owner_type, owner_id, storage_key, filename, content_type, size_bytes, checksum)
            VALUES (@id, @company, (SELECT project_id FROM test_case WHERE id = @case), 'CASE', @case, @key, @filename, 'application/pdf', 4, 'not-a-real-checksum')
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("case", caseId),
            ("key", storageKey),
            ("filename", filename));
        return id;
    }
}
