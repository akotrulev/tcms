namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>Starts and stops the harness's run for this temporary project (plan 046 D10).</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    [OneTimeSetUp]
    public Task StartAsync() => new SuiteSetup().StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => new SuiteSetup().StopAsync();
}
