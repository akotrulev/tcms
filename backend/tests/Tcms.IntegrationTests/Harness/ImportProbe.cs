using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>What an import left, read as <c>tcms_owner</c> with the company set (plan 030 Q3).</summary>
public sealed class ImportProbe(string ownerConnectionString)
{
    public Task<Guid> FirstStatusIdAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT id FROM issue_status WHERE project_id = @project ORDER BY position LIMIT 1",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("project", projectId));

    public Task<string> IssueKeyAtAsync(Guid companyId, Guid projectId, long keySeq, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT issue_key FROM issue WHERE project_id = @project AND key_seq = @seq",
            reader => reader.GetString(0),
            cancellationToken,
            ("project", projectId),
            ("seq", keySeq));

    public Task<long> KeySequenceOfAsync(Guid companyId, string issueKey, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT key_seq FROM issue WHERE issue_key = @key",
            reader => Convert.ToInt64(reader.GetValue(0), System.Globalization.CultureInfo.InvariantCulture),
            cancellationToken,
            ("key", issueKey));

    public Task<long> RunCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(companyId, "SELECT count(*) FROM import_run", reader => reader.GetInt64(0), cancellationToken);

    public Task<string> RunStatusAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId, "SELECT status FROM import_run WHERE id = @run", reader => reader.GetString(0), cancellationToken, ("run", runId));

    public Task<string?> RunFailureReasonAsync(Guid companyId, Guid runId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT failure_reason FROM import_run WHERE id = @run",
            reader => reader.IsDBNull(0) ? null : reader.GetString(0),
            cancellationToken,
            ("run", runId));

    public Task<string> DroppedReasonAsync(Guid companyId, string fieldName, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT reason FROM import_dropped_field WHERE field_name = @name",
            reader => reader.GetString(0),
            cancellationToken,
            ("name", fieldName));

    public Task<IReadOnlyList<string>> LabelNamesAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(companyId, "SELECT name FROM issue_label ORDER BY name", reader => reader.GetString(0), cancellationToken);

    public Task<long> LabelAssignmentCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(companyId, "SELECT count(*) FROM issue_label_assignment", reader => reader.GetInt64(0), cancellationToken);

    /// <summary>Every imported comment's text author and account author; the two are never both set.</summary>
    public Task<IReadOnlyList<CommentAuthor>> CommentAuthorsAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT external_author, created_by FROM issue_comment",
            reader => new CommentAuthor(
                reader.IsDBNull(0) ? null : reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetGuid(1)),
            cancellationToken);

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        Guid companyId, string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(sql, read, cancellationToken, parameters);
    }

    private async Task<T> SingleAsync<T>(
        Guid companyId, string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        var rows = await QueryAsync(companyId, sql, read, cancellationToken, parameters);
        return rows.Count == 1 ? rows[0] : throw new InvalidOperationException($"{rows.Count} rows, not one, from: {sql}");
    }
}

public sealed record CommentAuthor(string? ExternalAuthor, Guid? CreatedBy);
