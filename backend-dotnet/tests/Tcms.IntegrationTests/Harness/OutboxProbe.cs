using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A company's <c>outbox</c> rows, read as the superuser: ground truth past every policy.</summary>
public sealed class OutboxProbe(DbConnectionFactory connections)
{
    public async Task<IReadOnlyList<OutboxRow>> RowsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            """
            SELECT id, aggregate_type, aggregate_id, event_type, payload::text, status, attempts, next_attempt_at, last_error
              FROM outbox WHERE company_id = @company ORDER BY created_at, id
            """,
            connection);
        read.Parameters.AddWithValue("company", companyId);
        var rows = new List<OutboxRow>();
        await using var reader = await read.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new OutboxRow(
                reader.GetGuid(0),
                reader.GetString(1),
                await reader.IsDBNullAsync(2, cancellationToken) ? null : reader.GetGuid(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetInt32(6),
                await reader.IsDBNullAsync(7, cancellationToken) ? null : await reader.GetFieldValueAsync<DateTimeOffset>(7, cancellationToken),
                await reader.IsDBNullAsync(8, cancellationToken) ? null : reader.GetString(8)));
        }

        return rows;
    }

    /// <summary>The company's one row; none or several is the finding, named.</summary>
    public async Task<OutboxRow> OnlyAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(companyId, cancellationToken);
        return rows.Count == 1
            ? rows[0]
            : throw new InvalidOperationException($"Expected one outbox row for company {companyId}, found {rows.Count}.");
    }
}

public sealed record OutboxRow(
    Guid Id,
    string AggregateType,
    Guid? AggregateId,
    string EventType,
    string Payload,
    string Status,
    int Attempts,
    DateTimeOffset? NextAttemptAt,
    string? LastError);
