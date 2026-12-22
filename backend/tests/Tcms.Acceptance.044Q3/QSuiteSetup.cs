namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>Starts the harness's database and host for this temporary project (plan 044 D11). G1 deletes it when it folds the tests in.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
