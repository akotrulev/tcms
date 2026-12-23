using System.Collections.Concurrent;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The databases that fixtures hold one at a time: each a copy of the run's migrated database in the same container,
/// with a host over it. One is made only when every earlier one is held, so there are never more than there are workers,
/// and a returned one is handed to the next fixture with the rows it has, as the run's database is.
/// </summary>
public sealed class DatabasePool(PostgresFixture postgres) : IAsyncDisposable
{
    private readonly ConcurrentBag<IntegrationSuite> free = [];
    private readonly ConcurrentQueue<IntegrationSuite> made = [];
    private readonly SemaphoreSlim cloning = new(1, 1);
    private int count;

    public async Task<IntegrationSuite> RentAsync(CancellationToken cancellationToken)
    {
        if (free.TryTake(out var held))
        {
            return held;
        }

        // One copy of the template at a time.
        await cloning.WaitAsync(cancellationToken);
        try
        {
            var clone = await postgres.CloneAsync($"tcms_own_{++count}", cancellationToken);
            var database = IntegrationSuite.StartOn(clone);
            made.Enqueue(database);
            return database;
        }
        finally
        {
            cloning.Release();
        }
    }

    public void Return(IntegrationSuite database) => free.Add(database);

    /// <summary>Stops every host. The databases go with the container.</summary>
    public async ValueTask DisposeAsync()
    {
        foreach (var database in made)
        {
            await database.App.DisposeAsync();
        }

        cloning.Dispose();
    }
}
