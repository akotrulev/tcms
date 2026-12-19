using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Integration;

/// <summary>
/// Asked, judged and signed off all arrive: the port of the Java <c>ReviewNotificationTest</c>. Plans and reviews move through
/// their endpoints (plan 026's and 028's services), the events are delivered by the real dispatcher, and the notifiers are bound
/// through <see cref="IntegrationBinding.AddNotifiers"/> (B6).
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ReviewNotificationTests : DotnetOnlyTest
{
    /// <summary>Refused at once by the kernel, so nothing here waits on a timeout.</summary>
    private const string Webhook = "http://127.0.0.1:1/services/T0/B0/rEvIeWsEcReT";

    private static readonly ReviewSettingsDto ReviewOn = new()
    {
        ReviewEnabledCase = true,
        ReviewEnabledSuite = true,
        ReviewEnabledPlan = true,
        ReviewEnabledDoc = true,
        RequiredPeerReviews = 0,
        AuthorMayApproveOwnWork = true,
    };

    private TcmsAppFactory? host;
    private ApiClient? client;
    private NotificationDeliverySeeder seeder = null!;
    private NotificationWorld world = null!;
    private ReviewFlow reviews = null!;
    private OutboxFlow outbox = null!;

    private OutboxProbe Rows => new(Connections);

    private NotificationProbe Deliveries => new(Connections);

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
    public async Task SeedAProjectUnderReview()
    {
        client = ApiClient.ForHost(host!);
        seeder = new NotificationDeliverySeeder(Seed, host!, new IdentityProbe(Postgres.OwnerConnectionString));
        world = await seeder.SeedAsync(Cancellation);
        await client.Projects(world.LeadToken).UpdateSettingsAsync(world.Project, ReviewOn, HttpStatusCode.OK, Cancellation);
        reviews = new ReviewFlow(client, world.Project, Ids, Cancellation);
        outbox = new OutboxFlow(host!, world.Project);
    }

    [TearDown]
    public void CloseTheClient() => client?.Dispose();

    [Test]
    public async Task Should_DeliverTheRequest_When_SomebodyIsAskedToReview()
    {
        var channel = await seeder.ChannelAsync(world, new NotifierChannel("Reviews", Webhook, OutboxEvents.ReviewRequested), Cancellation);
        var review = await reviews.OpenPlanReviewAsync(world.LeadToken);
        await client!.Reviews(world.LeadToken).AssignAsync(
            world.Project, review, new ReviewAssignmentInput(null, world.Peer), HttpStatusCode.Created, Cancellation);

        await outbox.DispatchAsync(world.Company, Cancellation);

        var deliveries = await Deliveries.DeliveriesAsync(world.Company, Cancellation);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);
        Assert.That(deliveries.Select(delivery => delivery.EventType), Is.EqualTo(new[] { OutboxEvents.ReviewRequested }), state);
        var payload = (await Rows.RowsAsync(world.Company, Cancellation)).Single(row => row.EventType == OutboxEvents.ReviewRequested).Payload;
        Assert.Multiple(() =>
        {
            Assert.That(deliveries[0].ChannelId, Is.EqualTo(channel));
            Assert.That(payload, Does.Contain("\"subjectType\": \"PLAN\""), "integration may not read review or test_plan");
            Assert.That(payload, Does.Contain($"\"assigneeUserId\": \"{world.Peer}\""));
            Assert.That(payload, Does.Contain("\"assigneeTeamId\": null"));
        });
    }

    [Test]
    public async Task Should_DeliverOnlyTheSubscribedVerdict_When_APeerEndorsesAndThenAsksForChanges()
    {
        await seeder.ChannelAsync(
            world, new NotifierChannel("Only when it needs work", Webhook, OutboxEvents.ReviewChangesRequested), Cancellation);
        var review = await reviews.OpenPlanReviewAsync(world.LeadToken);

        await client!.Reviews(world.PeerToken).ParticipateAsync(
            world.Project, review, new ReviewVerdictDto { Verdict = "LGTM" }, HttpStatusCode.Created, Cancellation);
        await outbox.DispatchAsync(world.Company, Cancellation);
        var endorsed = await Rows.RowsAsync(world.Company, Cancellation);
        var afterEndorsement = await Deliveries.DeliveriesAsync(world.Company, Cancellation);

        await client.Reviews(world.PeerToken).ParticipateAsync(
            world.Project, review, new ReviewVerdictDto { Verdict = "CHANGES_REQUESTED" }, HttpStatusCode.Created, Cancellation);
        await outbox.DispatchAsync(world.Company, Cancellation);
        var asked = await Rows.RowsAsync(world.Company, Cancellation);
        var deliveries = await Deliveries.DeliveriesAsync(world.Company, Cancellation);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(endorsed.Count(row => row.EventType == OutboxEvents.ReviewEndorsed), Is.EqualTo(1), "an LGTM is an endorsement");
            Assert.That(endorsed.Count(row => row.EventType == OutboxEvents.ReviewChangesRequested), Is.Zero, "and not a request for changes");
            Assert.That(afterEndorsement, Is.Empty, "the channel asked for one of the two names only");
            Assert.That(asked.Count(row => row.EventType == OutboxEvents.ReviewChangesRequested), Is.EqualTo(1));
            Assert.That(deliveries.Select(delivery => delivery.EventType), Is.EqualTo(new[] { OutboxEvents.ReviewChangesRequested }), state);
        });
    }

    [Test]
    public async Task Should_DeliverTheSignOffWithItsVersion_When_ThePlanIsApproved()
    {
        await seeder.ChannelAsync(world, new NotifierChannel("Reviews", Webhook, OutboxEvents.ReviewApproved), Cancellation);
        var plan = await reviews.PlanAsync(world.LeadToken, "Release 24.1");
        await reviews.MovePlanAsync(world.LeadToken, plan, PlanStatusInputStatus.IN_REVIEW);
        await reviews.MovePlanAsync(world.LeadToken, plan, PlanStatusInputStatus.APPROVED);

        await outbox.DispatchAsync(world.Company, Cancellation);

        var deliveries = await Deliveries.DeliveriesAsync(world.Company, Cancellation);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);
        Assert.That(deliveries.Select(delivery => delivery.EventType), Is.EqualTo(new[] { OutboxEvents.ReviewApproved }), state);
        var payload = (await Rows.RowsAsync(world.Company, Cancellation)).Single(row => row.EventType == OutboxEvents.ReviewApproved).Payload;
        Assert.Multiple(() =>
        {
            Assert.That(payload, Does.Contain("\"subjectType\": \"PLAN\""));
            Assert.That(payload, Does.Contain($"\"approvedBy\": \"{world.Lead}\""));
            Assert.That(payload, Does.Contain("\"subjectVersionNo\": 1"), "the version somebody was asked to read, never re-stamped");
        });
    }

    [Test]
    public async Task Should_RecordAndDeliverNothing_When_ReviewIsSwitchedOff()
    {
        await client!.Projects(world.LeadToken).UpdateSettingsAsync(
            world.Project,
            ReviewOn with { ReviewEnabledCase = false, ReviewEnabledSuite = false, ReviewEnabledPlan = false, ReviewEnabledDoc = false },
            HttpStatusCode.OK,
            Cancellation);
        await seeder.ChannelAsync(world, new NotifierChannel("Reviews", Webhook, OutboxEvents.ReviewApproved), Cancellation);
        var plan = await reviews.PlanAsync(world.LeadToken, "Release 24.1");
        await reviews.MovePlanAsync(world.LeadToken, plan, PlanStatusInputStatus.IN_REVIEW);
        await reviews.MovePlanAsync(world.LeadToken, plan, PlanStatusInputStatus.APPROVED);

        await outbox.DispatchAsync(world.Company, Cancellation);

        var rows = await Rows.RowsAsync(world.Company, Cancellation);
        var deliveries = await Deliveries.DeliveriesAsync(world.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(rows.Count(row => row.EventType == OutboxEvents.ReviewApproved), Is.Zero, "no review was opened to sign off");
            Assert.That(deliveries, Is.Empty);
        });
    }

    [Test]
    public async Task Should_CountASecondAttemptOnOneRow_When_TheRequestIsRedelivered()
    {
        await seeder.ChannelAsync(world, new NotifierChannel("Reviews", Webhook, OutboxEvents.ReviewRequested), Cancellation);
        var review = await reviews.OpenPlanReviewAsync(world.LeadToken);
        await client!.Reviews(world.LeadToken).AssignAsync(
            world.Project, review, new ReviewAssignmentInput(null, world.Peer), HttpStatusCode.Created, Cancellation);
        await using var session = await SqlSession.AppInCompanyAsync(Connections, world.Company, Cancellation);

        await outbox.DispatchAsync(world.Company, Cancellation);
        await session.ExecuteAsync("UPDATE outbox SET next_attempt_at = 'epoch'", Cancellation);
        await outbox.DispatchAsync(world.Company, Cancellation);

        var deliveries = await Deliveries.DeliveriesAsync(world.Company, Cancellation);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);
        Assert.That(deliveries.Select(delivery => delivery.Attempt), Is.EqualTo(new[] { 2 }), state);
    }

    [Test]
    public async Task Should_SettleTheEventAsSent_When_NothingIsSubscribed()
    {
        var review = await reviews.OpenPlanReviewAsync(world.LeadToken);
        await client!.Reviews(world.LeadToken).AssignAsync(
            world.Project, review, new ReviewAssignmentInput(null, world.Peer), HttpStatusCode.Created, Cancellation);

        await outbox.DispatchAsync(world.Company, Cancellation);

        var row = (await Rows.RowsAsync(world.Company, Cancellation)).Single(entry => entry.EventType == OutboxEvents.ReviewRequested);
        var state = await Deliveries.OutboxStateAsync(world.Company, Webhook, Cancellation);
        Assert.That(row.Status, Is.EqualTo("SENT"), state);
    }
}
