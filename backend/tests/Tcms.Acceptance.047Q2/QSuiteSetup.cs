namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// Starts the harness's suite for this temporary project: <see cref="SuiteSetup"/> is a set-up fixture of another assembly, which
/// NUnit does not run here.
/// </summary>
[SetUpFixture]
public sealed class QSuiteSetup
{
    private readonly SuiteSetup suite = new();

    [OneTimeSetUp]
    public Task StartAsync() => suite.StartAsync();

    [OneTimeTearDown]
    public Task StopAsync() => suite.StopAsync();
}
