using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// What every nested fixture of <see cref="SuiteHistoryEndpointTests"/> stands on: <see cref="PlanSeeder"/>'s two fresh companies, a
/// session per persona, and the suites, cases and claim written through the real endpoints (<see cref="SuiteHistoryFlow"/>).
/// </summary>
[Category("BothBackends")]
public abstract class SuiteHistoryFixture : BothBackendsTest
{
    protected PlanWorld People { get; private set; } = null!;

    protected HistorySuites Suites { get; private set; } = null!;

    protected SuiteHistoryFlow Flow { get; private set; } = null!;

    protected string Lead { get; private set; } = string.Empty;

    protected string Engineer { get; private set; } = string.Empty;

    protected string NoGrant { get; private set; } = string.Empty;

    protected string Outsider { get; private set; } = string.Empty;

    [SetUp]
    public async Task SeedTheSuites()
    {
        People = await new PlanSeeder(Seed).SeedAsync("SH", Cancellation);
        Lead = await IssuedSessionAsync(People.Lead, People.Acme);
        Engineer = await IssuedSessionAsync(People.Engineer, People.Acme);
        NoGrant = await IssuedSessionAsync(People.NoGrant, People.Acme);
        Outsider = await IssuedSessionAsync(People.Outsider, People.Umbra);
        Flow = new SuiteHistoryFlow(Api, Seed, RunRows, Cancellation);
        Suites = await Flow.SuitesAsync(People, Lead);
    }
}

/// <summary>The fixture with its five runs (<see cref="SuiteHistoryFlow.TimelineAsync"/>).</summary>
public abstract class RecordedSuiteHistoryFixture : SuiteHistoryFixture
{
    protected IReadOnlyDictionary<string, Guid> Runs { get; private set; } = null!;

    [SetUp]
    public async Task BuildTheHistory()
    {
        Runs = await Flow.TimelineAsync(People, Suites, Lead, Engineer, TargetNow);
    }
}
