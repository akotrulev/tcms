namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>Starts the harness's database and host for this temporary project (plan 040 D10). G1 deletes it when it folds the tests in.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
