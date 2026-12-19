using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads and nudges <c>case_health</c>, its mirror <c>case_doc_link</c> and the fixture rows a test changes between two recomputes, as <c>tcms_owner</c>
/// with the company set (plan 027 Q7): the Java test read as the app role, which the row-level security binds the same way. Reads are of the columns
/// raw, so what is asserted is what the statements wrote.
/// </summary>
public sealed class CaseHealthProbe(string ownerConnectionString)
{
    /// <summary>The ten signal columns and the eleventh, in the order the Java test's <c>SIGNAL_COLUMNS</c> lists them — which is the order its assertions read.</summary>
    public static IReadOnlyList<string> SignalColumns { get; } =
    [
        "outdated_spec_changed",
        "stale_approval",
        "condition_drift",
        "stale_automation",
        "never_executed",
        "long_unexecuted",
        "unlinked",
        "failing_repeatedly",
        "orphaned",
        "undeclared_automation",
        "incomplete",
    ];

    /// <summary>The signal columns that are true on <paramref name="caseId"/>'s health row, in <see cref="SignalColumns"/> order; empty when there is no row.</summary>
    public async Task<IReadOnlyList<string>> SignalsAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        var read = await rows.QueryAsync(
            $"SELECT {string.Join(", ", SignalColumns)} FROM case_health WHERE case_id = @case",
            reader => SignalColumns.Where((_, index) => reader.GetBoolean(index)).ToList(),
            cancellationToken,
            ("case", caseId));
        return read.Count == 0 ? [] : read[0];
    }

    public async Task<bool> HasRowAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        var read = await rows.QueryAsync("SELECT 1 FROM case_health WHERE case_id = @case", reader => reader.GetInt32(0), cancellationToken, ("case", caseId));
        return read.Count > 0;
    }

    /// <summary>How many health rows <paramref name="companyId"/> holds.</summary>
    public async Task<long> RowCountAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return (await rows.QueryAsync("SELECT count(*) FROM case_health", reader => reader.GetInt64(0), cancellationToken))[0];
    }

    /// <summary>When the row was derived, or null when it does not exist.</summary>
    public async Task<DateTimeOffset?> ComputedAtAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        var read = await rows.QueryAsync(
            "SELECT computed_at FROM case_health WHERE case_id = @case", reader => reader.GetFieldValue<DateTimeOffset>(0), cancellationToken, ("case", caseId));
        return read.Count == 0 ? null : read[0];
    }

    public async Task<StoredLastResult?> LastResultAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        var read = await rows.QueryAsync(
            """
            SELECT last_status_kind, last_executed_at, last_release_version, last_configuration_name, never_executed
              FROM case_health WHERE case_id = @case
            """,
            reader => new StoredLastResult(
                reader.IsDBNull(0) ? null : reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetBoolean(4)),
            cancellationToken,
            ("case", caseId));
        return read.Count == 0 ? null : read[0];
    }

    /// <summary>
    /// The live cases of the company whose last result disagrees with itself, or that have no health row at all: <c>never_executed</c> must be exactly
    /// "<c>last_executed_at</c> is null", and the kind and the moment are written together. Computed in one query over every live case, so the sweep covers
    /// the case nobody thought about.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> LastResultDisagreementsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await rows.QueryAsync(
            """
            SELECT c.id FROM test_case c LEFT JOIN case_health h ON h.case_id = c.id
             WHERE c.deleted_at IS NULL
               AND (h.case_id IS NULL
                    OR h.never_executed <> (h.last_executed_at IS NULL)
                    OR (h.last_status_kind IS NULL) <> (h.last_executed_at IS NULL))
            """,
            reader => reader.GetGuid(0),
            cancellationToken);
    }

    /// <summary>Every mirrored link of one case, in the order the read path gets them.</summary>
    public async Task<IReadOnlyList<MirroredLink>> MirroredAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await rows.QueryAsync(
            """
            SELECT id, target_kind, relationship, page_id, page_key, page_title, block_id, block_excerpt, external_repo, external_path,
                   external_line_start, external_line_end, external_commit_sha, external_url, stale
              FROM case_doc_link WHERE case_id = @case ORDER BY target_kind, page_key, block_id
            """,
            reader => new MirroredLink(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                Nullable<Guid>(reader, 3),
                Text(reader, 4),
                Text(reader, 5),
                Nullable<Guid>(reader, 6),
                Text(reader, 7),
                Text(reader, 8),
                Text(reader, 9),
                Nullable<int>(reader, 10),
                Nullable<int>(reader, 11),
                Text(reader, 12),
                Text(reader, 13),
                reader.GetBoolean(14)),
            cancellationToken,
            ("case", caseId));
    }

    /// <summary>Sets one signal column of a row by hand, as a stale flag an earlier tick left behind.</summary>
    public async Task SetSignalAsync(Guid companyId, Guid caseId, string column, bool value, CancellationToken cancellationToken)
    {
        if (!SignalColumns.Contains(column))
        {
            throw new ArgumentException($"{column} is no case_health signal column.", nameof(column));
        }

        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        await rows.ExecuteAsync($"UPDATE case_health SET {column} = @value WHERE case_id = @case", cancellationToken, ("value", value), ("case", caseId));
        await rows.CommitAsync(cancellationToken);
    }

    /// <summary>Sets every signal column of a row, as every stale flag an earlier tick could have left behind.</summary>
    public async Task SetEverySignalAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        await rows.ExecuteAsync(
            $"UPDATE case_health SET {string.Join(", ", SignalColumns.Select(column => $"{column} = true"))} WHERE case_id = @case",
            cancellationToken,
            ("case", caseId));
        await rows.CommitAsync(cancellationToken);
    }

    /// <summary>Links <paramref name="caseId"/> to a block between two recomputes, under <paramref name="linkId"/>.</summary>
    public async Task LinkAsync(Guid companyId, Guid linkId, Guid caseId, Guid blockId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        await rows.ExecuteAsync(
            """
            INSERT INTO doc_link (id, company_id, source_type, source_id, target_kind, target_block_id, relationship)
            VALUES (@id, @company, 'TEST_CASE', @case, 'DOC_BLOCK', @block, 'VERIFIES')
            """,
            cancellationToken,
            ("id", linkId),
            ("company", companyId),
            ("case", caseId),
            ("block", blockId));
        await rows.CommitAsync(cancellationToken);
    }

    public async Task WithdrawLinkAsync(Guid companyId, Guid linkId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        await rows.ExecuteAsync("DELETE FROM doc_link WHERE id = @link", cancellationToken, ("link", linkId));
        await rows.CommitAsync(cancellationToken);
    }

    /// <summary>Deletes every execution of one case: the run it was recorded in was removed.</summary>
    public async Task RemoveExecutionsAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        await rows.ExecuteAsync("DELETE FROM test_execution WHERE case_id = @case", cancellationToken, ("case", caseId));
        await rows.CommitAsync(cancellationToken);
    }

    /// <summary>Puts a membership of <paramref name="companyId"/> in <paramref name="status"/>: re-inviting somebody is this update.</summary>
    public async Task SetMembershipAsync(Guid companyId, Guid userId, string status, CancellationToken cancellationToken)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        await rows.ExecuteAsync(
            "UPDATE company_membership SET status = @status WHERE company_id = @company AND user_id = @user",
            cancellationToken,
            ("status", status),
            ("company", companyId),
            ("user", userId));
        await rows.CommitAsync(cancellationToken);
    }

    private static string? Text(NpgsqlDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static T? Nullable<T>(NpgsqlDataReader reader, int ordinal)
        where T : struct =>
        reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<T>(ordinal);
}
