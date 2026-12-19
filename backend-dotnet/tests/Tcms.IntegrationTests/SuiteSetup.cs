using Tcms.IntegrationTests.Harness;

[assembly: Parallelizable(ParallelScope.Fixtures)]

namespace Tcms.IntegrationTests;

/// <summary>
/// Starts the run's database and host once, before any fixture, and stops it after the last. Fixtures run in parallel:
/// every test seeds its own companies under fresh UUIDv7 ids and reads only those ids, so no two tests share
/// a row (plan 025 Q1).
/// </summary>
[SetUpFixture]
public sealed class SuiteSetup
{
    private static IntegrationSuite? current;

    /// <summary>The running suite; read by fixtures after this class's one-time setup.</summary>
    public static IntegrationSuite Current =>
        current ?? throw new InvalidOperationException("The suite has not started: SuiteSetup.StartAsync has not run.");

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        current = await IntegrationSuite.StartAsync(TestContext.CurrentContext.CancellationToken);
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        await Current.DisposeAsync();
    }
}
