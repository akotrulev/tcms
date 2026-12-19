using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>notification_delivery</c> row.</summary>
public sealed record DeliveryRow(Guid ChannelId, string EventType, string Status, int Attempt, string? Error);

/// <summary>A company's deliveries and the state of its outbox, read as the superuser: ground truth past every policy.</summary>
public sealed class NotificationProbe(DbConnectionFactory connections)
{
    public async Task<IReadOnlyList<DeliveryRow>> DeliveriesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var read = new NpgsqlCommand(
            "SELECT channel_id, event_type, status, attempt, error FROM notification_delivery WHERE company_id = @company ORDER BY created_at, id",
            connection);
        read.Parameters.AddWithValue("company", companyId);
        var rows = new List<DeliveryRow>();
        await using var reader = await read.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new DeliveryRow(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt32(3),
                await reader.IsDBNullAsync(4, cancellationToken) ? null : reader.GetString(4)));
        }

        return rows;
    }

    /// <summary>
    /// One line per outbox row, <c>type status attempts: last error</c>, for an assertion message: it says why nothing was
    /// delivered, with <paramref name="webhook"/> and its secret tail written out of it.
    /// </summary>
    public async Task<string> OutboxStateAsync(Guid companyId, string webhook, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(webhook);
        var tail = webhook[(webhook.LastIndexOf('/') + 1)..];
        var rows = await new OutboxProbe(connections).RowsAsync(companyId, cancellationToken);
        return string.Join(
            "; ",
            rows.Select(row => $"{row.EventType} {row.Status} {row.Attempts}: {row.LastError}"
                .Replace(webhook, "<webhook>", StringComparison.Ordinal)
                .Replace(tail, "<tail>", StringComparison.Ordinal)));
    }
}
