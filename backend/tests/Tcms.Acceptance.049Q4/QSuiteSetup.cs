namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>Starts and stops the harness's run for this temporary project (plan 049 D12).</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    [OneTimeSetUp]
    public Task StartAsync() => new SuiteSetup().StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => new SuiteSetup().StopAsync();
}
