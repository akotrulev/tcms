using System.Data.Common;
using System.Text.Json;
using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A live <c>test_case</c> row as the create tests read it back, ordered by <c>key_seq</c>.</summary>
public sealed record StoredCase(
    Guid Id, string Key, long KeySeq, string Title, string? Objective, string Lifecycle, Guid? OwnerId, Guid? CreatedBy, bool HasCreatedAt);

/// <summary>A <c>test_step</c> row: its id, position, action and expected result.</summary>
public sealed record StoredStep(Guid Id, int Position, string Action, string? ExpectedResult);

/// <summary>A <c>test_case_version</c> row: its number, the stored snapshot, the comment, the pin and the author.</summary>
public sealed record StoredVersion(int VersionNo, VersionSnapshot Snapshot, string? ChangeComment, bool Pinned, Guid? CreatedBy);

/// <summary>What an import left on a case: the scenario's text, the file it came from and the line it began at.</summary>
public sealed record StoredImport(string Source, string Path, string Line);

/// <summary>An <c>attachment</c> row of a case: its id, the key its bytes are stored under and the checksum recorded for them.</summary>
public sealed record StoredAttachment(Guid Id, string StorageKey, string? Checksum);

/// <summary>An <c>audit_event</c> row of a case write: the columns the tests assert on and its <c>changes</c> text.</summary>
public sealed record StoredAudit(Guid Id, Guid CompanyId, Guid? ProjectId, Guid? ActorUserId, string Action, string TargetType, IReadOnlyList<Guid> TargetIds, string Changes)
{
    /// <summary>The top-level entry <paramref name="name"/> of <see cref="Changes"/> as JSON text reads it (<c>8</c>, <c>true</c>).</summary>
    public string Change(string name)
    {
        using var document = JsonDocument.Parse(Changes);
        return document.RootElement.GetProperty(name).GetRawText();
    }

    /// <summary>The top-level string entry <paramref name="name"/> of <see cref="Changes"/>, unescaped.</summary>
    public string ChangeString(string name)
    {
        using var document = JsonDocument.Parse(Changes);
        return document.RootElement.GetProperty(name).GetString()!;
    }
}

/// <summary>The snapshot a version stores — the whole resolved case, as JSON — read for the members a test names.</summary>
public sealed class VersionSnapshot(string json)
{
    public string Title => Read(root => root.GetProperty("title").GetString()!);

    public string Key => Read(root => root.GetProperty("key").GetString()!);

    public int CurrentVersionNo => Read(root => root.GetProperty("currentVersionNo").GetInt32());

    /// <summary>Whether the snapshot carries a member called <paramref name="name"/>, whatever its value.</summary>
    public bool Has(string name) => Read(root => root.TryGetProperty(name, out _));

    public int StepCount => Read(root => root.GetProperty("steps").GetArrayLength());

    public string? StepKeyword(int index) => StepText(index, "keyword");

    public string? StepDocString(int index) => StepText(index, "docString");

    /// <summary>The cell at (<paramref name="row"/>, <paramref name="column"/>) of step <paramref name="index"/>'s data table.</summary>
    public string StepDataTableCell(int index, int row, int column) =>
        Read(root => root.GetProperty("steps")[index].GetProperty("dataTable")[row][column].GetString()!);

    private string? StepText(int index, string member) =>
        Read(root => root.GetProperty("steps")[index].GetProperty(member).GetString());

    private T Read<T>(Func<JsonElement, T> read)
    {
        using var document = JsonDocument.Parse(json);
        return read(document.RootElement);
    }
}

/// <summary>
/// Reads what a case write left behind as <c>tcms_owner</c> on the target's database, in a transaction set to the company so
/// row-level security is in force (plan 027 Q3). The Java tests read these through the app role; an empty answer here is a
/// real one for the same reason.
/// </summary>
public sealed class CaseWriteProbe(string ownerConnectionString)
{
    /// <summary>Live cases of <paramref name="projectId"/> ordered by <c>key_seq</c> — the only column that may order a key.</summary>
    public Task<IReadOnlyList<StoredCase>> CasesInAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            """
            SELECT id, key, key_seq, title, objective, lifecycle_status, owner_id, created_by, created_at IS NOT NULL
              FROM test_case WHERE project_id = @project AND deleted_at IS NULL ORDER BY key_seq ASC
            """,
            async reader => new StoredCase(
                await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
                await reader.GetFieldValueAsync<string>(1, cancellationToken),
                await reader.GetFieldValueAsync<long>(2, cancellationToken),
                await reader.GetFieldValueAsync<string>(3, cancellationToken),
                await reader.IsDBNullAsync(4, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(4, cancellationToken),
                await reader.GetFieldValueAsync<string>(5, cancellationToken),
                await reader.IsDBNullAsync(6, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(6, cancellationToken),
                await reader.IsDBNullAsync(7, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(7, cancellationToken),
                await reader.GetFieldValueAsync<bool>(8, cancellationToken)),
            cancellationToken,
            ("project", projectId));

    /// <summary>The versions of <paramref name="caseId"/>, newest first.</summary>
    public Task<IReadOnlyList<StoredVersion>> VersionsOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            """
            SELECT version_no, snapshot::text, change_comment, pinned, created_by
              FROM test_case_version WHERE case_id = @case ORDER BY version_no DESC
            """,
            async reader => new StoredVersion(
                await reader.GetFieldValueAsync<int>(0, cancellationToken),
                new VersionSnapshot(await reader.GetFieldValueAsync<string>(1, cancellationToken)),
                await reader.IsDBNullAsync(2, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(2, cancellationToken),
                await reader.GetFieldValueAsync<bool>(3, cancellationToken),
                await reader.IsDBNullAsync(4, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(4, cancellationToken)),
            cancellationToken,
            ("case", caseId));

    /// <summary>The steps of <paramref name="caseId"/> in position order.</summary>
    public Task<IReadOnlyList<StoredStep>> StepsOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT id, position, action, expected_result FROM test_step WHERE case_id = @case ORDER BY position ASC",
            async reader => new StoredStep(
                await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
                await reader.GetFieldValueAsync<int>(1, cancellationToken),
                await reader.GetFieldValueAsync<string>(2, cancellationToken),
                await reader.IsDBNullAsync(3, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(3, cancellationToken)),
            cancellationToken,
            ("case", caseId));

    /// <summary>Every audit row of <paramref name="companyId"/>, newest first; rows of one instant fall back to write order.</summary>
    public Task<IReadOnlyList<StoredAudit>> AuditRowsAsync(Guid companyId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            """
            SELECT id, company_id, project_id, actor_user_id, action, target_type, target_ids, changes::text
              FROM audit_event ORDER BY occurred_at DESC, xmin::text::bigint DESC
            """,
            async reader => new StoredAudit(
                await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
                await reader.GetFieldValueAsync<Guid>(1, cancellationToken),
                await reader.IsDBNullAsync(2, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(2, cancellationToken),
                await reader.IsDBNullAsync(3, cancellationToken) ? null : await reader.GetFieldValueAsync<Guid>(3, cancellationToken),
                await reader.GetFieldValueAsync<string>(4, cancellationToken),
                await reader.GetFieldValueAsync<string>(5, cancellationToken),
                await reader.GetFieldValueAsync<Guid[]>(6, cancellationToken),
                await reader.IsDBNullAsync(7, cancellationToken) ? "{}" : await reader.GetFieldValueAsync<string>(7, cancellationToken)),
            cancellationToken);

    /// <summary>The <c>action</c> of every audit row of <paramref name="companyId"/>, oldest first.</summary>
    public async Task<IReadOnlyList<string>> AuditActionsAsync(Guid companyId, CancellationToken cancellationToken) =>
        (await AuditRowsAsync(companyId, cancellationToken)).Select(row => row.Action).Reverse().ToList();

    /// <summary>How many rows <paramref name="table"/> holds in <paramref name="companyId"/>; <paramref name="table"/> is a literal of the test.</summary>
    public Task<long> RowCountAsync(Guid companyId, string table, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, $"SELECT count(*) FROM {table}", cancellationToken);

    /// <summary>The id of the live case whose <c>automation_key</c> is <paramref name="automationKey"/>.</summary>
    public Task<Guid> CaseIdOfAutomationKeyAsync(Guid companyId, string automationKey, CancellationToken cancellationToken) =>
        ScalarAsync<Guid>(
            companyId,
            "SELECT id FROM test_case WHERE automation_key = @key AND deleted_at IS NULL",
            cancellationToken,
            ("key", automationKey));

    /// <summary>The provenance the import wrote on the case keyed <paramref name="automationKey"/>.</summary>
    public async Task<StoredImport> ImportedOfAsync(Guid companyId, string automationKey, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            companyId,
            "SELECT imported_source, imported_path, imported_line::text FROM test_case WHERE automation_key = @key",
            async reader => new StoredImport(
                await reader.GetFieldValueAsync<string>(0, cancellationToken),
                await reader.GetFieldValueAsync<string>(1, cancellationToken),
                await reader.GetFieldValueAsync<string>(2, cancellationToken)),
            cancellationToken,
            ("key", automationKey));
        return rows.Count == 1 ? rows[0] : throw new AssertionException($"expected one case keyed {automationKey}, read {rows.Count}");
    }

    /// <summary>The automation keys of the live cases below key sequence 900 — what the import allocated, not what the fixture wrote — in key order.</summary>
    public Task<IReadOnlyList<string>> ImportedAutomationKeysAsync(Guid companyId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT automation_key FROM test_case WHERE automation_key IS NOT NULL AND deleted_at IS NULL AND key_seq < 900 ORDER BY key_seq",
            reader => reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken);

    /// <summary>How many suite attachments <paramref name="caseId"/> declines.</summary>
    public Task<long> OptOutCountOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM case_condition_optout WHERE case_id = @case", cancellationToken, ("case", caseId));

    /// <summary>How many condition attachments <paramref name="caseId"/> carries, either kind.</summary>
    public Task<long> ConditionCountOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM case_condition WHERE case_id = @case", cancellationToken, ("case", caseId));

    public Task<string> TitleOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        ScalarAsync<string>(companyId, "SELECT title FROM test_case WHERE id = @case", cancellationToken, ("case", caseId));

    public Task<long> LockVersionOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT lock_version FROM test_case WHERE id = @case", cancellationToken, ("case", caseId));

    /// <summary>
    /// One column of one case as text — the delta tests are about columns the payload never named, and whether a value
    /// <em>survived</em> is answered as well by <c>"240"</c> as by <c>240</c>. <paramref name="column"/> is a literal of the
    /// test, never user input.
    /// </summary>
    public async Task<string?> ColumnOfAsync(Guid companyId, Guid caseId, string column, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            companyId,
            $"SELECT {column}::text FROM test_case WHERE id = @case",
            async reader => await reader.IsDBNullAsync(0, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken,
            ("case", caseId));
        return rows.Count == 1 ? rows[0] : throw new AssertionException($"expected case {caseId} in company {companyId}, read {rows.Count} rows");
    }

    public async Task<Guid?> SuiteIdOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            companyId,
            "SELECT suite_id FROM test_case WHERE id = @case",
            async reader => await reader.IsDBNullAsync(0, cancellationToken) ? (Guid?)null : await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
            cancellationToken,
            ("case", caseId));
        return rows.Count == 1 ? rows[0] : throw new AssertionException($"expected case {caseId} in company {companyId}, read {rows.Count} rows");
    }

    /// <summary>The tags a case carries in <c>case_tag</c>, whatever the API chooses to serve, in tag order.</summary>
    public Task<IReadOnlyList<string>> TagsOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT tag FROM case_tag WHERE case_id = @case ORDER BY tag",
            reader => reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken,
            ("case", caseId));

    /// <summary>The classification values a case holds, whichever of them the API serves.</summary>
    public Task<IReadOnlyList<Guid>> ClassificationOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT value_id FROM case_classification WHERE case_id = @case",
            reader => reader.GetFieldValueAsync<Guid>(0, cancellationToken),
            cancellationToken,
            ("case", caseId));

    /// <summary>
    /// The id of the company-level value called <paramref name="name"/> on the dimension keyed <paramref name="dimensionKey"/> —
    /// looked up, not pinned, so a test runs against the vocabulary <c>tcms_seed_company_defaults</c> really creates.
    /// </summary>
    public Task<Guid> CompanyValueIdAsync(Guid companyId, string dimensionKey, string name, CancellationToken cancellationToken) =>
        ScalarAsync<Guid>(
            companyId,
            """
            SELECT v.id FROM classification_value v JOIN classification_dimension d ON d.id = v.dimension_id
             WHERE d.company_id = @company AND d.project_id IS NULL AND d.key = @dimension AND v.name = @name
            """,
            cancellationToken,
            ("company", companyId),
            ("dimension", dimensionKey),
            ("name", name));

    /// <summary>
    /// <c>case_flake.quarantined</c> of <paramref name="caseId"/>, or null when the case has no row there at all (plan 027 Q4): a
    /// release of a case never quarantined must not leave a row whose every column is a default.
    /// </summary>
    public async Task<bool?> QuarantinedAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            companyId,
            "SELECT quarantined FROM case_flake WHERE case_id = @case",
            reader => reader.GetFieldValueAsync<bool>(0, cancellationToken),
            cancellationToken,
            ("case", caseId));
        return rows.Count == 1 ? rows[0] : rows.Count == 0 ? null : throw new AssertionException($"case_flake holds {rows.Count} rows for {caseId}");
    }

    /// <summary>The people who hold a buffered draft on <paramref name="caseId"/>: the table's key is (case, user).</summary>
    public Task<IReadOnlyList<Guid>> DraftUsersAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT user_id FROM test_case_draft WHERE case_id = @case",
            reader => reader.GetFieldValueAsync<Guid>(0, cancellationToken),
            cancellationToken,
            ("case", caseId));

    /// <summary>Every draft row of <paramref name="companyId"/>, whichever case and person.</summary>
    public Task<long> DraftRowCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM test_case_draft", cancellationToken);

    /// <summary>Every version row of <paramref name="companyId"/>, whichever case.</summary>
    public Task<long> VersionRowCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT count(*) FROM test_case_version", cancellationToken);

    /// <summary>The file rows of <paramref name="caseId"/>, whatever the store holds under their keys.</summary>
    public Task<IReadOnlyList<StoredAttachment>> AttachmentsOfAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT id, storage_key, checksum FROM attachment WHERE owner_type = 'CASE' AND owner_id = @case ORDER BY created_at, id",
            async reader => new StoredAttachment(
                await reader.GetFieldValueAsync<Guid>(0, cancellationToken),
                await reader.GetFieldValueAsync<string>(1, cancellationToken),
                await reader.IsDBNullAsync(2, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(2, cancellationToken)),
            cancellationToken,
            ("case", caseId));

    /// <summary>One column of the <c>ai_proposal</c> row <paramref name="proposalId"/> as text (plan 027 Q6); <paramref name="column"/> is a literal of the test.</summary>
    public async Task<string?> ProposalColumnAsync(Guid companyId, Guid proposalId, string column, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            companyId,
            $"SELECT {column}::text FROM ai_proposal WHERE id = @proposal",
            async reader => await reader.IsDBNullAsync(0, cancellationToken) ? null : await reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken,
            ("proposal", proposalId));
        return rows.Count == 1 ? rows[0] : throw new AssertionException($"expected proposal {proposalId} in company {companyId}, read {rows.Count} rows");
    }

    /// <summary>The <c>event_type</c> of every outbox row of <paramref name="companyId"/>, oldest first.</summary>
    public Task<IReadOnlyList<string>> OutboxEventTypesAsync(Guid companyId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT event_type FROM outbox ORDER BY created_at, id",
            reader => reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken);

    /// <summary>The <c>status</c> of every <paramref name="eventType"/> outbox row of <paramref name="companyId"/>.</summary>
    public Task<IReadOnlyList<string>> OutboxStatusesAsync(Guid companyId, string eventType, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT status FROM outbox WHERE event_type = @type ORDER BY created_at, id",
            reader => reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken,
            ("type", eventType));

    private async Task<T> ScalarAsync<T>(
        Guid companyId, string sql, CancellationToken cancellationToken, params (string Name, object Value)[] parameters)
    {
        var rows = await ReadAsync(companyId, sql, reader => reader.GetFieldValueAsync<T>(0, cancellationToken), cancellationToken, parameters);
        return rows.Count == 1 ? rows[0] : throw new AssertionException($"expected one row, read {rows.Count}: {sql}");
    }

    private async Task<IReadOnlyList<T>> ReadAsync<T>(
        Guid companyId,
        string sql,
        Func<DbDataReader, Task<T>> read,
        CancellationToken cancellationToken,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ownerConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var company = new NpgsqlCommand("SELECT set_config('app.current_company', @company, true)", connection, transaction))
        {
            company.Parameters.AddWithValue("company", companyId.ToString("D"));
            await company.ExecuteNonQueryAsync(cancellationToken);
        }

        var rows = new List<T>();
        await using (var command = new NpgsqlCommand(sql, connection, transaction))
        {
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(await read(reader));
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return rows;
    }
}
