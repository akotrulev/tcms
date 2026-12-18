using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// What every nested fixture of <see cref="ExecutionEndpointTests"/> stands on: <see cref="RunSeeder"/>'s two fresh
/// companies, a session for each persona, and cases authored through the real <c>POST /cases</c>, so the pinned version
/// an execution reads is the one <c>repository</c> writes and not a fixture's idea of it. Runs and executions are seeded
/// by the test that needs them (<see cref="ExecutionSeeder"/>), so an anonymous test makes none.
/// </summary>
[Category("BothBackends")]
public abstract class ExecutionEndpointFixture : BothBackendsTest
{
    protected RunWorld World { get; private set; } = null!;

    protected PlanWorld People => World.People;

    protected RunCases Cases { get; private set; } = null!;

    protected ExecutionSeeder Sheets { get; private set; } = null!;

    protected string Lead { get; private set; } = string.Empty;

    protected string Engineer { get; private set; } = string.Empty;

    protected string Viewer { get; private set; } = string.Empty;

    protected string NoGrant { get; private set; } = string.Empty;

    protected string Outsider { get; private set; } = string.Empty;

    /// <summary>Automation Service: holds <c>result:submit</c> and <c>run:create</c>, and not <c>run:execute</c>.</summary>
    protected string Robot { get; private set; } = string.Empty;

    [SetUp]
    public async Task SeedTheProjects()
    {
        World = await new RunSeeder(Seed, RunRows).SeedAsync("EX", Cancellation);
        Sheets = new ExecutionSeeder(Seed, RunRows);
        Lead = await IssuedSessionAsync(People.Lead, People.Acme);
        Engineer = await IssuedSessionAsync(People.Engineer, People.Acme);
        Viewer = await IssuedSessionAsync(People.Viewer, People.Acme);
        NoGrant = await IssuedSessionAsync(People.NoGrant, People.Acme);
        Outsider = await IssuedSessionAsync(People.Outsider, People.Umbra);
        Robot = await IssuedSessionAsync(World.Robot, People.Acme);
        Cases = await new RunFlow(Api, Seed, Cancellation).CasesAsync(World, Lead, Outsider);
    }
}
