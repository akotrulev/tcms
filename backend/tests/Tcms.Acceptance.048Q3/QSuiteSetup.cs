namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>Starts the harness's suite for this temporary project (plan 048 D11); the gate task deletes it when it folds the tests in.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
