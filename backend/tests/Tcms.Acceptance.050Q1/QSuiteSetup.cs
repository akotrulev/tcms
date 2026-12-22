[assembly: Parallelizable(ParallelScope.Fixtures)]

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>Starts and stops the harness's suite for this project (plan 050 D9); G1 deletes it with the project.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
