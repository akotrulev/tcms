using System.Data.Common;
using Npgsql;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads the review rows past the API (plan 026 Q6), as <c>tcms_owner</c> in a transaction set to the company, so a
/// refusal that answered 400 and wrote anyway is visible — what the Java tests read through the app role.
/// </summary>
public sealed class ReviewProbe(string ownerConnectionString)
{
    /// <summary>How many IN_REVIEW reviews the subject has — the partial unique index allows one.</summary>
    public Task<long> OpenReviewCountAsync(Guid companyId, ReviewSubjectType subjectType, Guid subjectId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(
            companyId,
            "SELECT count(*) FROM review WHERE subject_type = @type AND subject_id = @subject AND state = 'IN_REVIEW'",
            cancellationToken,
            ("type", subjectType.ToString()),
            ("subject", subjectId));

    public Task<long> ParticipationCountAsync(Guid companyId, Guid reviewId, CancellationToken cancellationToken) =>
        CountOnReviewAsync(companyId, "review_participation", reviewId, cancellationToken);

    public Task<long> CommentCountAsync(Guid companyId, Guid reviewId, CancellationToken cancellationToken) =>
        CountOnReviewAsync(companyId, "review_comment", reviewId, cancellationToken);

    public Task<long> AssignmentCountAsync(Guid companyId, Guid reviewId, CancellationToken cancellationToken) =>
        CountOnReviewAsync(companyId, "review_assignment", reviewId, cancellationToken);

    /// <summary>How many of the review's comments are resolved.</summary>
    public Task<long> ResolvedCountAsync(Guid companyId, Guid reviewId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(
            companyId,
            "SELECT count(*) FROM review_comment WHERE review_id = @review AND resolved_at IS NOT NULL",
            cancellationToken,
            ("review", reviewId));

    /// <summary>How many outbox occurrences of <paramref name="eventType"/> the review recorded, by <c>aggregate_id</c>.</summary>
    public Task<long> OccurrenceCountAsync(Guid companyId, Guid reviewId, string eventType, CancellationToken cancellationToken) =>
        ScalarAsync<long>(
            companyId,
            "SELECT count(*) FROM outbox WHERE aggregate_id = @review AND event_type = @type",
            cancellationToken,
            ("review", reviewId),
            ("type", eventType));

    /// <summary>The occurrence's payload as Postgres renders <c>jsonb</c> back, with its own spacing.</summary>
    public Task<string> OccurrencePayloadAsync(Guid companyId, Guid reviewId, string eventType, CancellationToken cancellationToken) =>
        ScalarAsync<string>(
            companyId,
            "SELECT payload::text FROM outbox WHERE aggregate_id = @review AND event_type = @type",
            cancellationToken,
            ("review", reviewId),
            ("type", eventType));

    /// <summary><c>test_plan.status</c> as stored.</summary>
    public Task<string> PlanStatusAsync(Guid companyId, Guid planId, CancellationToken cancellationToken) =>
        ScalarAsync<string>(companyId, "SELECT status FROM test_plan WHERE id = @plan", cancellationToken, ("plan", planId));

    /// <summary><c>test_plan.current_version_no</c> as stored.</summary>
    public Task<int> PlanVersionAsync(Guid companyId, Guid planId, CancellationToken cancellationToken) =>
        ScalarAsync<int>(companyId, "SELECT current_version_no FROM test_plan WHERE id = @plan", cancellationToken, ("plan", planId));

    private Task<long> CountOnReviewAsync(Guid companyId, string table, Guid reviewId, CancellationToken cancellationToken) =>
        ScalarAsync<long>(companyId, $"SELECT count(*) FROM {table} WHERE review_id = @review", cancellationToken, ("review", reviewId));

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
