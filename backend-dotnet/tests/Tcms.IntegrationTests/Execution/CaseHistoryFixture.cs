using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// What every nested fixture of <see cref="CaseHistoryEndpointTests"/> stands on: <see cref="PlanSeeder"/>'s two fresh companies and
/// flat suites, a session per persona, and the four cases authored through <c>POST /cases</c>.
/// </summary>
[Category("BothBackends")]
public abstract class CaseHistoryFixture : BothBackendsTest
{
    protected PlanWorld People { get; private set; } = null!;

    protected PlanSuites Suites { get; private set; } = null!;

    protected HistoryCases Cases { get; private set; } = null!;

    protected CaseHistoryFlow Flow { get; private set; } = null!;

    protected string Lead { get; private set; } = string.Empty;

    protected string Engineer { get; private set; } = string.Empty;

    protected string NoGrant { get; private set; } = string.Empty;

    protected string Outsider { get; private set; } = string.Empty;

    [SetUp]
    public async Task SeedTheCases()
    {
        var seeder = new PlanSeeder(Seed);
        People = await seeder.SeedAsync("CH", Cancellation);
        Suites = await seeder.SuitesAsync(People, Cancellation);
        Lead = await IssuedSessionAsync(People.Lead, People.Acme);
        Engineer = await IssuedSessionAsync(People.Engineer, People.Acme);
        NoGrant = await IssuedSessionAsync(People.NoGrant, People.Acme);
        Outsider = await IssuedSessionAsync(People.Outsider, People.Umbra);
        Flow = new CaseHistoryFlow(Api, Seed, RunRows, Cancellation);
        Cases = await Flow.CasesAsync(People, Suites, Lead);
    }
}

/// <summary>The fixture with case A's life recorded (<see cref="CaseHistoryFlow.TimelineAsync"/>).</summary>
public abstract class RecordedCaseHistoryFixture : CaseHistoryFixture
{
    [SetUp]
    public async Task BuildTheTimeline()
    {
        await Flow.TimelineAsync(People, Suites, Cases, Lead, Engineer, TargetNow);
    }
}
