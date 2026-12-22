namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>Starts and stops the harness's run for this temporary project's assembly (plan 042 D11); G1 deletes it.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
