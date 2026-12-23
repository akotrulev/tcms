using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Provisioning;

/// <summary>
/// The base of plan 026 Q7's fixtures: one <see cref="OperatorVerbRunner"/> per fixture over the run's Postgres, and
/// the flows and probes over it. In process: the verbs run in this one.
/// Each fixture has a database of its own: its verbs write and export whole companies and the instance's own rows. The
/// console the verbs write to is the process's, and <see cref="FlowConsole"/> gives each run its own writers.
/// </summary>
[OwnDatabase]
public abstract class OperatorVerbTest : InProcessTest
{
    private OperatorVerbRunner? runner;

    protected OperatorVerbRunner Runner => runner ?? throw new InvalidOperationException("The runner starts in OneTimeSetUp.");

    protected OperatorVerbFlow Verbs => new(Runner);

    protected ExportFlow Exports => new(Verbs, Runner, Seed, Ids);

    protected ProvisioningProbe Rows => new(Postgres);

    protected AccessProbe Access => new(Postgres.OwnerConnectionString);

    protected ExportCoverage Coverage => new(Connections);

    [OneTimeSetUp]
    public void StartTheRunner() => runner = new OperatorVerbRunner(Postgres);

    [OneTimeTearDown]
    public void DisposeTheRunner() => runner?.Dispose();
}
