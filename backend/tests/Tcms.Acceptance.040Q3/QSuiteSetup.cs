namespace Tcms.IntegrationTests;

/// <summary>Starts the harness's run for this temporary project (plan 040 D10); G1 deletes it.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
