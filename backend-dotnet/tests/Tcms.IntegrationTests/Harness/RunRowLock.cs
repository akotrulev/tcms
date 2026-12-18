using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A second writer of one <c>test_run</c> row, held open: its statement runs and is not committed, so a request that then
/// writes the same row waits for it (plan 028 Q3). That is how the Java tests' interleaves — a close that lands while a
/// result is in flight, two first results at once — are made to happen over HTTP, on either backend, in one order every time.
/// </summary>
public sealed class RunRowLock : IAsyncDisposable
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(20);

    private const string WaitersSql =
        """
        WITH RECURSIVE waiting AS (
            SELECT pid FROM pg_stat_activity WHERE @holder = ANY(pg_blocking_pids(pid))
            UNION
            SELECT a.pid FROM pg_stat_activity a JOIN waiting w ON w.pid = ANY(pg_blocking_pids(a.pid)))
        SELECT count(*) FROM waiting
        """;

    private readonly CompanyTransaction writer;
    private readonly string connectionString;
    private readonly int holder;

    private RunRowLock(CompanyTransaction writer, string connectionString, int holder)
    {
        this.writer = writer;
        this.connectionString = connectionString;
        this.holder = holder;
    }

    /// <summary>Runs <paramref name="sql"/> over run <c>@run</c> in an open transaction of the company.</summary>
    public static async Task<RunRowLock> HoldAsync(
        string ownerConnectionString, Guid companyId, Guid runId, string sql, CancellationToken cancellationToken)
    {
        var writer = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        await writer.ExecuteAsync(sql, cancellationToken, ("run", runId));
        var holder = await writer.QueryAsync("SELECT pg_backend_pid()", reader => reader.GetInt32(0), cancellationToken);
        return new RunRowLock(writer, ownerConnectionString, holder[0]);
    }

    /// <summary>
    /// Returns once <paramref name="waiters"/> sessions wait on this transaction, directly or behind one that does, or once
    /// <paramref name="requests"/> have answered without waiting — which the test's own status assertion then judges.
    /// </summary>
    public async Task AwaitWaitersAsync(int waiters, Task requests, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requests);
        await using var connection = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(connectionString) { Pooling = true, MaxPoolSize = 20 }.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Deadline);
        using var tick = new PeriodicTimer(Poll);
        while (!requests.IsCompleted)
        {
            await using var count = new NpgsqlCommand(WaitersSql, connection);
            count.Parameters.AddWithValue("holder", holder);
            if (await count.ExecuteScalarAsync(deadline.Token) is long waiting && waiting >= waiters)
            {
                return;
            }

            await tick.WaitForNextTickAsync(deadline.Token);
        }
    }

    public Task CommitAsync(CancellationToken cancellationToken) => writer.CommitAsync(cancellationToken);

    public ValueTask DisposeAsync() => writer.DisposeAsync();
}
