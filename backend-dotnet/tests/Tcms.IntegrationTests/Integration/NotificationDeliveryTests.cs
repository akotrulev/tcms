using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Integration;

/// <summary>
/// A closed run reaches a channel, and the address does not leak: the port of the Java <c>NotificationDeliveryTest</c>. The
/// run is completed through the endpoint (plan 028's service), the event is delivered by the real dispatcher, and the notifier
/// is bound through <see cref="IntegrationBinding.AddNotifiers"/> (B6).
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class NotificationDeliveryTests : DotnetOnlyTest
{
    /// <summary>Refused at once by the kernel, so nothing here waits on a timeout.</summary>
    private const string Webhook = "http://127.0.0.1:1/services/T0/B0/AcMeSeCrEtTaIl";

    private const string Tail = "AcMeSeCrEtTaIl";

    private TcmsAppFactory? host;
    private ApiClient? client;
    private NotificationDeliverySeeder seeder = null!;
    private NotificationWorld world = null!;
    private OutboxFlow outbox = null!;
    private Guid run;

    private OutboxProbe Rows => new(Connections);

    private NotificationProbe Deliveries => new(Connections);

    private RunClient Runs => client!.Runs(world.LeadToken);

    [OneTimeSetUp]
    public void StartTheNotifierHost() => host = NotificationDeliverySeeder.StartHost(Postgres.AppConnectionStringPooled);

    [OneTimeTearDown]
    public async Task StopTheHost()
    {
        if (host is not null)
        {
            await host.DisposeAsync();
        }
    }

    [SetUp]
    public async Task SeedARunUnderWay()
    {
        client = ApiClient.ForHost(host!);
        seeder = new NotificationDeliverySeeder(Seed, host!, new IdentityProbe(Postgres.OwnerConnectionString));
        world = await seeder.SeedAsync(Cancellation);
        run = await Seed.RunInProgressAsync(world.Company, world.Project, new RunRow("ND-1", 1), Cancellation);
        outbox = new OutboxFlow(host!, run);
    }

    [TearDown]
    public void CloseTheClient() => client?.Dispose();

    [Test]
    public async Task Should_RecordOneOccurrenceWithItsPayload_When_TheRunCompletes()
    {
        await Runs.SetStatusAsync(world.Project, run, new CaseBody().With("status", "COMPLETED"), HttpStatusCode.OK, Cancellation);

        var rows = await Rows.RowsAsync(world.Company, Cancellation);

        Assert.That(rows, Has.Count.EqualTo(1), "exactly one occurrence, not one per handler");
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].AggregateType, Is.EqualTo("run"));
            Assert.That(rows[0].AggregateId, Is.EqualTo(run));
            Assert.That(rows[0].EventType, Is.EqualTo(OutboxEvents.RunCompleted));
            Assert.That(rows[0].Payload, Does.Contain("\"runKey\": \"ND-1\""), "integration may not read test_run");
            Assert.That(rows[0].Payload, Does.Contain($"\"projectId\": \"{world.Project}\""));
            Assert.That(rows[0].Payload, Does.Contain("\"status\": \"COMPLETED\""));
        });
    }

    [Test]
    public async Task Should_RecordNothing_When_TheRunIsAbortedAndReopened()
    {
        await Runs.SetStatusAsync(world.Project, run, new CaseBody().With("status", "ABORTED"), HttpStatusCode.OK, Cancellation);
        await Runs.SetStatusAsync(world.Project, run, new CaseBody().With("status", "IN_PROGRESS"), HttpStatusCode.OK, Cancellation);

        var rows = await Rows.RowsAsync(world.Company, Cancellation);

        Assert.That(rows, Is.Empty, "a reopened run must not be announced as finished");
    }

    [Test]
    public async Task Should_AttemptTheSubscribedChannel_When_TheEventIsDelivered()
    {
        var channel = await seeder.ChannelAsync(world, new NotifierChannel("Releases", Webhook, OutboxEvents.RunCompleted), Cancellation);
        await Runs.SetStatusAsync(world.Project, run, new CaseBody().With("status", "COMPLETED"), HttpStatusCode.OK, Cancellation);

        await outbox.DispatchAsync(world.Company, Cancellation);

        var deliveries = await Deliveries.DeliveriesAsync(world.Company, Cancellation);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);
        Assert.That(deliveries, Has.Count.EqualTo(1), state);
        Assert.Multiple(() =>
        {
            Assert.That(deliveries[0].ChannelId, Is.EqualTo(channel));
            Assert.That(deliveries[0].EventType, Is.EqualTo(OutboxEvents.RunCompleted));
            Assert.That(deliveries[0].Status, Is.EqualTo("FAILED"));
            Assert.That(deliveries[0].Attempt, Is.EqualTo(1));
            Assert.That(string.IsNullOrWhiteSpace(deliveries[0].Error), Is.False, "a failed delivery says why");
        });
    }

    [Test]
    public async Task Should_KeepTheAddressOutOfBothErrorColumns_When_TheDeliveryFails()
    {
        await seeder.ChannelAsync(world, new NotifierChannel("Releases", Webhook, OutboxEvents.RunCompleted), Cancellation);
        await Runs.SetStatusAsync(world.Project, run, new CaseBody().With("status", "COMPLETED"), HttpStatusCode.OK, Cancellation);

        await outbox.DispatchAsync(world.Company, Cancellation);

        var deliveries = await Deliveries.DeliveriesAsync(world.Company, Cancellation);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);
        Assert.That(deliveries, Has.Count.EqualTo(1), state);
        var error = deliveries[0].Error ?? string.Empty;
        var lastError = (await Rows.OnlyAsync(world.Company, Cancellation)).LastError ?? string.Empty;
        Assert.Multiple(() =>
        {
            Assert.That(error.Contains(Tail, StringComparison.Ordinal), Is.False, "notification_delivery.error holds the webhook's secret");
            Assert.That(error.Contains(Webhook, StringComparison.Ordinal), Is.False, "notification_delivery.error holds the webhook");
            Assert.That(error.Contains("[redacted]", StringComparison.Ordinal), Is.True, "the address the client quoted is replaced");
            Assert.That(lastError.Contains(Tail, StringComparison.Ordinal), Is.False, "outbox.last_error holds the webhook's secret");
            Assert.That(lastError.Contains("127.0.0.1", StringComparison.Ordinal), Is.False, "outbox.last_error holds the destination");
            Assert.That(lastError.Contains("Releases", StringComparison.Ordinal), Is.True, state);
        });
    }

    [Test]
    public async Task Should_CountASecondAttemptOnOneRow_When_TheEventIsRedelivered()
    {
        await seeder.ChannelAsync(world, new NotifierChannel("Releases", Webhook, OutboxEvents.RunCompleted), Cancellation);
        await Runs.SetStatusAsync(world.Project, run, new CaseBody().With("status", "COMPLETED"), HttpStatusCode.OK, Cancellation);
        await using var session = await SqlSession.AppInCompanyAsync(Connections, world.Company, Cancellation);

        await outbox.DispatchAsync(world.Company, Cancellation);
        await session.ExecuteAsync("UPDATE outbox SET next_attempt_at = 'epoch'", Cancellation);
        await outbox.DispatchAsync(world.Company, Cancellation);

        var deliveries = await Deliveries.DeliveriesAsync(world.Company, Cancellation);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);
        Assert.That(deliveries.Select(delivery => delivery.Attempt), Is.EqualTo(new[] { 2 }), state);
    }

    [Test]
    public async Task Should_AttemptNothing_When_TheRunDoesNotClearTheThreshold()
    {
        await seeder.ChannelAsync(world, new NotifierChannel("Only when it breaks", Webhook, OutboxEvents.RunCompleted, MinFailures: 1), Cancellation);
        await Runs.SetStatusAsync(world.Project, run, new CaseBody().With("status", "COMPLETED"), HttpStatusCode.OK, Cancellation);

        await outbox.DispatchAsync(world.Company, Cancellation);

        var row = await Rows.OnlyAsync(world.Company, Cancellation);
        var deliveries = await Deliveries.DeliveriesAsync(world.Company, Cancellation);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(row.Status, Is.EqualTo("SENT"), state);
            Assert.That(deliveries, Is.Empty, "this run has no executions, so no failures");
        });
    }

    [Test]
    public async Task Should_AttemptNothing_When_TheChannelIsDisabled()
    {
        await seeder.ChannelAsync(world, new NotifierChannel("Releases", Webhook, OutboxEvents.RunCompleted, Enabled: false), Cancellation);
        await Runs.SetStatusAsync(world.Project, run, new CaseBody().With("status", "COMPLETED"), HttpStatusCode.OK, Cancellation);

        await outbox.DispatchAsync(world.Company, Cancellation);

        var row = await Rows.OnlyAsync(world.Company, Cancellation);
        var deliveries = await Deliveries.DeliveriesAsync(world.Company, Cancellation);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(row.Status, Is.EqualTo("SENT"), state);
            Assert.That(deliveries, Is.Empty, "switched off cannot mean delivered but not shown");
        });
    }

    [Test]
    public async Task Should_SettleTheEventAsSent_When_NothingIsSubscribed()
    {
        await Runs.SetStatusAsync(world.Project, run, new CaseBody().With("status", "COMPLETED"), HttpStatusCode.OK, Cancellation);

        await outbox.DispatchAsync(world.Company, Cancellation);

        var row = await Rows.OnlyAsync(world.Company, Cancellation);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);
        Assert.That(row.Status, Is.EqualTo("SENT"), state);
    }
}
