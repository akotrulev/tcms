using NUnit.Framework.Internal;
using Tcms.IntegrationTests.Harness;

[assembly: Parallelizable(ParallelScope.Fixtures)]

namespace Tcms.IntegrationTests;

/// <summary>
/// Starts the run's database and host once, before any fixture, and stops it after the last. Fixtures run in parallel:
/// every test seeds its own companies under fresh UUIDv7 ids and reads only those ids, so no two tests share
/// a row (plan 025 Q1). A fixture whose tests reach across companies is marked
/// <see cref="OwnDatabaseAttribute"/> and runs on a database no other fixture holds meanwhile.
/// </summary>
[SetUpFixture]
public sealed class SuiteSetup
{
    private static IntegrationSuite? current;
    private static DatabasePool? databases;

    /// <summary>
    /// The suite the running fixture is on: its own database's when it holds one, otherwise the run's. Read by fixtures
    /// after this class's one-time setup.
    /// </summary>
    public static IntegrationSuite Current =>
        (TestExecutionContext.CurrentContext.TestObject as ILeasesDatabase)?.Lease.Held
        ?? current
        ?? throw new InvalidOperationException("The suite has not started: SuiteSetup.StartAsync has not run.");

    /// <summary>The databases fixtures hold one at a time.</summary>
    public static DatabasePool Databases =>
        databases ?? throw new InvalidOperationException("The suite has not started: SuiteSetup.StartAsync has not run.");

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        current = await IntegrationSuite.StartAsync(TestContext.CurrentContext.CancellationToken);
        databases = new DatabasePool(current.Postgres);
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        await databases!.DisposeAsync();
        await current!.DisposeAsync();
    }
}
