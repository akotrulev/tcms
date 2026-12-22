[assembly: Parallelizable(ParallelScope.Fixtures)]

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>Starts and stops the harness's suite for this temporary project: NUnit runs only the setup fixtures of the assembly under test.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    [OneTimeSetUp]
    public Task StartAsync() => new SuiteSetup().StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => new SuiteSetup().StopAsync();
}
