using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// The two events that ask for a recompute — <c>execution.results_changed</c> (028's producer) and <c>documentation.links_changed</c> (029's) — recorded through
/// <c>IOutbox</c> and delivered by the dispatcher, with nothing waiting on either plan (027 §2): the module claims both and runs one whole-company recompute for each.
/// The Java handlers (<c>HealthRecomputeOnResultsChanged</c>, <c>HealthRecomputeOnLinksChanged</c>) are three lines and had no test of their own; these are the plan's.
/// </summary>
/// <remarks>
/// <para>
/// <c>DotnetOnly</c> with a host of its own: <see cref="OutboxBinding.HostSettings"/> (no background loop), so the test is the only dispatcher and the delivery it
/// asserts is its own pass, not a race with a timer. The module's stand-in handler claims both types and fails with <c>NotImplementedException("B8")</c>, which the
/// dispatcher records on the row, so every failure message here carries the row's <c>last_error</c>: red on B8 and nothing else.
/// </para>
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class CaseHealthRecomputeEventTests : DotnetOnlyTest
{
    private TcmsAppFactory? host;
    private CaseHealthWorld world = null!;
    private CaseHealthFlow flow = null!;
    private CaseHealthProbe health = null!;

    private OutboxProbe Rows => new(Connections);

    [OneTimeSetUp]
    public void StartAHostWithNoBackgroundDispatcher()
    {
        host = TcmsAppFactory.WithSettings(
            Postgres.AppConnectionStringPooled,
            OutboxBinding.HostSettings.Select(setting => (setting.Key, setting.Value)).ToList());
        host.Start();
    }

    [OneTimeTearDown]
    public async Task StopTheHost()
    {
        if (host is not null)
        {
            await host.DisposeAsync();
        }
    }

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        world = await new CaseHealthSeeder(Seed, Postgres.OwnerConnectionString, Ids).SeedAsync(host!.Time.GetUtcNow(), Cancellation);
        flow = new CaseHealthFlow(host);
        health = new CaseHealthProbe(Postgres.OwnerConnectionString);
    }

    [Test]
    public async Task Event_Should_RecomputeTheCompany_When_ResultsChangedIsDelivered()
    {
        await flow.RecordAsync(world.Acme, OutboxEvents.ResultsChanged, Cancellation);

        var delivered = await flow.DispatchAsync(world.Acme, Cancellation);

        var row = await Rows.OnlyAsync(world.Acme, Cancellation);
        Assert.That(delivered, Is.EqualTo(1), $"outbox row {row.Status}, attempts {row.Attempts}: {row.LastError}");
        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("never"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "the recompute the event asked for has run over every live case of the company");
    }

    [Test]
    public async Task Event_Should_MirrorTheLinks_When_LinksChangedIsDelivered()
    {
        await flow.RecordAsync(world.Acme, OutboxEvents.DocLinksChanged, Cancellation);

        var delivered = await flow.DispatchAsync(world.Acme, Cancellation);

        var row = await Rows.OnlyAsync(world.Acme, Cancellation);
        Assert.That(delivered, Is.EqualTo(1), $"outbox row {row.Status}, attempts {row.Attempts}: {row.LastError}");
        Assert.That(await health.MirroredAsync(world.Acme, world.Case("linked"), Cancellation), Has.Count.EqualTo(1), "the mirror is rewritten by the same recompute");
    }

    [Test]
    public async Task Event_Should_RecomputeOnce_When_TwoProducersRecordBeforeItIsDelivered()
    {
        await flow.RecordAsync(world.Acme, OutboxEvents.ResultsChanged, Cancellation);
        await flow.RecordAsync(world.Acme, OutboxEvents.ResultsChanged, Cancellation);

        var delivered = await flow.DispatchAsync(world.Acme, Cancellation);

        var rows = await Rows.RowsAsync(world.Acme, Cancellation);
        Assert.That(rows, Has.Count.EqualTo(1), "a coalesced signal: one delivery serves every producer");
        Assert.That(delivered, Is.EqualTo(1), $"outbox row {rows[0].Status}, attempts {rows[0].Attempts}: {rows[0].LastError}");
    }

    [Test]
    public async Task Event_Should_LeaveAnotherCompanyUnmeasured_When_OneCompanysEventIsDelivered()
    {
        await flow.RecordAsync(world.Acme, OutboxEvents.ResultsChanged, Cancellation);

        var delivered = await flow.DispatchAsync(world.Acme, Cancellation);

        var row = await Rows.OnlyAsync(world.Acme, Cancellation);
        Assert.That(delivered, Is.EqualTo(1), $"outbox row {row.Status}, attempts {row.Attempts}: {row.LastError}");
        Assert.That(
            await health.HasRowAsync(world.Umbra, world.Case("foreign"), Cancellation),
            Is.False,
            "the handler runs in the company of the row it was handed, and Umbra's cases are nobody's to measure from here");
    }
}
