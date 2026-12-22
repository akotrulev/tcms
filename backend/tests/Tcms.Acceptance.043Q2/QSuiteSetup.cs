namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>Starts the harness's suite for this project: NUnit runs no setup fixture of a referenced assembly.</summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
