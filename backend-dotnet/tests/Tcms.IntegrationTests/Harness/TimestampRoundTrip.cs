using Npgsql;
using NpgsqlTypes;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Writes instants to a <c>timestamptz</c> column and reads them back, in order, on one owner session's temporary
/// table — what every stamped row does to its instant.
/// </summary>
public sealed class TimestampRoundTrip(DbConnectionFactory connections)
{
    public async Task<IReadOnlyList<DateTimeOffset>> RoundTripAsync(
        IReadOnlyList<DateTimeOffset> stamps, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stamps);
        await using var connection = await connections.OpenOwnerAsync(cancellationToken);
        await SqlStatement.RunAsync(connection, "CREATE TEMPORARY TABLE clock_round_trip (ordinal int, stamped timestamptz)", cancellationToken);
        await using (var insert = new NpgsqlCommand(
                         "INSERT INTO clock_round_trip (ordinal, stamped) SELECT * FROM unnest(@ordinals, @stamps)", connection))
        {
            insert.Parameters.AddWithValue("ordinals", Enumerable.Range(0, stamps.Count).ToArray());
            insert.Parameters.AddWithValue("stamps", NpgsqlDbType.Array | NpgsqlDbType.TimestampTz, stamps.ToArray());
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var read = new NpgsqlCommand("SELECT stamped FROM clock_round_trip ORDER BY ordinal", connection);
        var readBack = new List<DateTimeOffset>();
        await using var rows = await read.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            readBack.Add(await rows.GetFieldValueAsync<DateTimeOffset>(0, cancellationToken));
        }

        return readBack;
    }
}
