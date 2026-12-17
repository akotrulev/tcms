using System.Data.Common;
using System.Text.Json;
using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads the suite rows the suite tests assert on (plan 027 Q1) as <c>tcms_owner</c> on the target's database — what the Java
/// tests read through the app role. Every read runs in a transaction set to the company, so RLS is in force and an empty
/// answer is a real one.
/// </summary>
public sealed class SuiteProbe(string ownerConnectionString)
{
    public Task<IReadOnlyList<Guid>> LiveSuiteIdsAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT id FROM suite WHERE project_id = @project AND deleted_at IS NULL",
            reader => reader.GetFieldValueAsync<Guid>(0, cancellationToken),
            cancellationToken,
            ("project", projectId));

    public Task<string> NameAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        ScalarAsync<string>(companyId, "SELECT name FROM suite WHERE id = @suite", cancellationToken, ("suite", suiteId));

    public async Task<DateTimeOffset?> DeletedAtAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            companyId,
            "SELECT deleted_at FROM suite WHERE id = @suite",
            async reader => await reader.IsDBNullAsync(0, cancellationToken)
                ? (DateTimeOffset?)null
                : await reader.GetFieldValueAsync<DateTimeOffset>(0, cancellationToken),
            cancellationToken,
            ("suite", suiteId));
        return rows.Count == 1 ? rows[0] : throw new AssertionException($"suite {suiteId} is not visible to company {companyId}");
    }

    public Task<long> LockVersionAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, "SELECT lock_version FROM suite WHERE id = @suite", cancellationToken, ("suite", suiteId));

    public Task<string> StatusAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        ScalarAsync<string>(
            companyId, "SELECT lifecycle_status FROM suite WHERE id = @suite", cancellationToken, ("suite", suiteId));

    public Task<int> CurrentVersionNoAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        ScalarAsync<int>(
            companyId, "SELECT current_version_no FROM suite WHERE id = @suite", cancellationToken, ("suite", suiteId));

    public Task<IReadOnlyList<int>> VersionNumbersAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT version_no FROM suite_version WHERE suite_id = @suite ORDER BY version_no",
            reader => reader.GetFieldValueAsync<int>(0, cancellationToken),
            cancellationToken,
            ("suite", suiteId));

    public async Task<IReadOnlyList<Guid>> SnapshotCaseIdsAsync(
        Guid companyId, Guid suiteId, int versionNo, CancellationToken cancellationToken)
    {
        var snapshot = await ScalarAsync<string>(
            companyId,
            "SELECT snapshot::text FROM suite_version WHERE suite_id = @suite AND version_no = @version",
            cancellationToken,
            ("suite", suiteId),
            ("version", versionNo));
        using var document = JsonDocument.Parse(snapshot);
        return document.RootElement.GetProperty("caseIds").EnumerateArray().Select(id => id.GetGuid()).ToList();
    }

    public Task<long> LiveCaseCountAsync(Guid companyId, Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(
            companyId,
            "SELECT count(*) FROM test_case WHERE project_id = @project AND suite_id = @suite AND deleted_at IS NULL",
            cancellationToken,
            ("project", projectId),
            ("suite", suiteId));

    public Task<IReadOnlyList<string>> TagRulesAsync(Guid companyId, Guid suiteId, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT tag FROM suite_tag_rule WHERE suite_id = @suite ORDER BY tag",
            reader => reader.GetFieldValueAsync<string>(0, cancellationToken),
            cancellationToken,
            ("suite", suiteId));

    public Task<IReadOnlyList<int>> AttachmentPositionsAsync(
        Guid companyId, Guid suiteId, string kind, CancellationToken cancellationToken) =>
        ReadAsync(
            companyId,
            "SELECT position FROM suite_condition WHERE suite_id = @suite AND kind = @kind ORDER BY position",
            reader => reader.GetFieldValueAsync<int>(0, cancellationToken),
            cancellationToken,
            ("suite", suiteId),
            ("kind", kind));

    /// <summary>The id of the one PRE attachment of <paramref name="conditionId"/> on <paramref name="suiteId"/>.</summary>
    public Task<Guid> PreAttachmentIdAsync(Guid companyId, Guid suiteId, Guid conditionId, CancellationToken cancellationToken) =>
        ScalarAsync<Guid>(
            companyId,
            "SELECT id FROM suite_condition WHERE suite_id = @suite AND condition_id = @condition AND kind = 'PRE'",
            cancellationToken,
            ("suite", suiteId),
            ("condition", conditionId));

    public Task<long> OptOutsAgainstAsync(Guid companyId, Guid suiteConditionId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(
            companyId,
            "SELECT count(*) FROM case_condition_optout WHERE suite_condition_id = @attachment",
            cancellationToken,
            ("attachment", suiteConditionId));

    /// <summary>
    /// The <c>changes</c> text of each audit row by its action, the newest of an action winning — the map the Java tests
    /// read. The .NET host's clock is a fake that need not move, so rows of one instant fall back to write order.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, string>> AuditChangesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var rows = await ReadAsync(
            companyId,
            "SELECT action, changes::text FROM audit_event ORDER BY occurred_at, xmin::text::bigint",
            async reader => (
                Action: await reader.GetFieldValueAsync<string>(0, cancellationToken),
                Changes: await reader.IsDBNullAsync(1, cancellationToken)
                    ? string.Empty
                    : await reader.GetFieldValueAsync<string>(1, cancellationToken)),
            cancellationToken);
        var byAction = new Dictionary<string, string>();
        foreach (var (action, changes) in rows)
        {
            byAction[action] = changes;
        }

        return byAction;
    }

    /// <summary>
    /// The composition version the newest review of <paramref name="suiteId"/> in <paramref name="state"/> pinned itself to —
    /// <c>review.subject_version_no</c>.
    /// </summary>
    public Task<int> PinnedVersionNoAsync(Guid companyId, Guid suiteId, string state, CancellationToken cancellationToken) =>
        ScalarAsync<int>(
            companyId,
            """
            SELECT subject_version_no FROM review
             WHERE subject_id = @suite AND subject_type = 'SUITE' AND state = @state
             ORDER BY created_at DESC LIMIT 1
            """,
            cancellationToken,
            ("suite", suiteId),
            ("state", state));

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
        await using (var company = new NpgsqlCommand(
                         "SELECT set_config('app.current_company', @company, true)", connection, transaction))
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
