[assembly: Parallelizable(ParallelScope.Fixtures)]

namespace Tcms.IntegrationTests;

/// <summary>Starts the harness's run for this temporary project (plan 049 D12); deleted when G1 folds the tests in.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
