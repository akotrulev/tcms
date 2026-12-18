using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// What every nested fixture of <see cref="PlanStatisticsEndpointTests"/> stands on: <see cref="PlanSeeder"/>'s two fresh companies,
/// their flat suites with <c>Payments</c> claiming by the tag <c>refunds</c>, and a session per persona.
/// </summary>
[Category("BothBackends")]
public abstract class PlanStatisticsFixture : BothBackendsTest
{
    protected PlanWorld People { get; private set; } = null!;

    protected PlanSuites Suites { get; private set; } = null!;

    protected string Lead { get; private set; } = string.Empty;

    protected string Engineer { get; private set; } = string.Empty;

    protected string Viewer { get; private set; } = string.Empty;

    protected string NoGrant { get; private set; } = string.Empty;

    protected string Outsider { get; private set; } = string.Empty;

    [SetUp]
    public async Task SeedTheProjects()
    {
        var seeder = new PlanSeeder(Seed);
        People = await seeder.SeedAsync("PS", Cancellation);
        Suites = await seeder.SuitesAsync(People, Cancellation);
        await Seed.SuiteTagRuleAsync(People.Acme, Suites.Payments, "refunds", Cancellation);
        Lead = await IssuedSessionAsync(People.Lead, People.Acme);
        Engineer = await IssuedSessionAsync(People.Engineer, People.Acme);
        Viewer = await IssuedSessionAsync(People.Viewer, People.Acme);
        NoGrant = await IssuedSessionAsync(People.NoGrant, People.Acme);
        Outsider = await IssuedSessionAsync(People.Outsider, People.Umbra);
    }
}

/// <summary>The fixture with its plans, runs and recorded verdicts (<see cref="PlanStatisticsFlow"/>).</summary>
public abstract class StagedStatisticsFixture : PlanStatisticsFixture
{
    protected StatisticsSheet Sheet { get; private set; } = null!;

    [SetUp]
    public async Task RecordTheFixtureRuns()
    {
        Sheet = await new PlanStatisticsFlow(Api, Seed, RunRows, Cancellation)
            .BuildAsync(People, Suites, Lead, Engineer, TargetNow);
    }
}
