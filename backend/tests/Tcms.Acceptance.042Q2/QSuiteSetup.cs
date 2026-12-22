namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>Starts and stops the harness's database and host for this temporary project; G1 deletes it with the project.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
