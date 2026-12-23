namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>Starts the harness's database and host for this assembly; the harness's own set-up fixture runs only in its assembly.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
