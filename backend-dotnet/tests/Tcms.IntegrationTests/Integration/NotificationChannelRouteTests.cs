using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Integration;

/// <summary>
/// <c>/projects/{projectId}/notification-channels</c>, both backends (plan 029 D1). The Java is
/// <c>NotificationChannelController</c>: list <c>:64</c>, get <c>:72</c>, deliveries <c>:89</c>, create <c>:99</c>,
/// update <c>:121</c>, delete <c>:133</c>. No route here sends anything to a channel.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class NotificationChannelRouteTests : BothBackendsTest
{
    private const string SeeDetail = "You do not have permission to see this project's notification channels.";
    private const string ChangeDetail = "You do not have permission to change this project's notification channels.";
    private const string Hint = "…TaIl";

    private IntegrationWorld world = null!;
    private Guid channel;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string outsider = string.Empty;

    public delegate Task<RestResponse> ChannelCall(
        NotificationChannelClient channels, Guid project, Guid channel, CancellationToken cancellationToken);

    private static IEnumerable<TestCaseData> Reads()
    {
        yield return Call("list", (channels, project, _, ct) => channels.ListRawAsync(project, ct));
        yield return Call("get", (channels, project, id, ct) => channels.GetRawAsync(project, id, ct));
        yield return Call("deliveries", (channels, project, id, ct) => channels.DeliveriesRawAsync(project, id, ct));
    }

    private static IEnumerable<TestCaseData> Writes()
    {
        yield return Call("create", (channels, project, _, ct) => channels.CreateRawAsync(project, IntegrationBodies.Channel("Mine"), ct));
        yield return Call("update", (channels, project, id, ct) => channels.UpdateRawAsync(project, id, IntegrationBodies.Channel("Theirs"), null, ct));
        yield return Call("delete", (channels, project, id, ct) => channels.DeleteRawAsync(project, id, ct));
    }

    private static IEnumerable<TestCaseData> Operations() => Reads().Concat(Writes());

    private static IEnumerable<TestCaseData> RowOperations() => Operations().Where(row => (string)row.Arguments[1]! is not ("list" or "create"));

    private static TestCaseData Call(string name, ChannelCall call) => new TestCaseData(call, name).SetArgDisplayNames(name);

    [SetUp]
    public async Task SeedAChannel()
    {
        world = await new IntegrationSeeder(Seed).SeedAsync(Cancellation);
        channel = await Seed.NotificationChannelAsync(
            world.Acme,
            world.Banking,
            new NotificationChannelRow("SLACK", "Releases", Secret: System.Security.Cryptography.RandomNumberGenerator.GetBytes(48), SecretHint: Hint),
            Cancellation);
        await Seed.NotificationSubscriptionAsync(world.Acme, channel, OutboxEvents.RunCompleted, 2, Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [TestCase(Method.Get, "")]
    [TestCase(Method.Post, "")]
    [TestCase(Method.Get, "/00000000-0000-4000-8000-000000000001")]
    [TestCase(Method.Put, "/00000000-0000-4000-8000-000000000001")]
    [TestCase(Method.Delete, "/00000000-0000-4000-8000-000000000001")]
    [TestCase(Method.Get, "/00000000-0000-4000-8000-000000000001/deliveries")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string suffix)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(
            method, $"/api/v1/projects/{world.Banking:D}/notification-channels{suffix}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Should_ListChannelsByNameWithNoCredential_When_TheLeadReads()
    {
        await Seed.NotificationChannelAsync(world.Acme, world.Banking, new NotificationChannelRow("EMAIL", "Leads"), Cancellation);

        var response = await Api.NotificationChannels(lead).ListRawAsync(world.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var listed = ApiClient.Deserialize<List<NotificationChannel>>(response);
        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(row => row.Name), Is.EqualTo(new[] { "Leads", "Releases" }));
            Assert.That(listed.Select(row => row.SecretHint), Is.EqualTo(new[] { null, Hint }));
            Assert.That(new ServedJson(ApiClient.Body(response)).ItemNames(), Does.Not.Contain("secret"));
        });
    }

    [Test]
    public async Task Should_ServeTheChannelAndItsSubscription_When_TheLeadReadsIt()
    {
        var response = await Api.NotificationChannels(lead).GetRawAsync(world.Banking, channel, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var read = ApiClient.Deserialize<NotificationChannel>(response);
        Assert.Multiple(() =>
        {
            Assert.That(read.Id, Is.EqualTo(channel));
            Assert.That(read.ProjectId, Is.EqualTo(world.Banking));
            Assert.That(read.Kind, Is.EqualTo(NotificationChannelKind.SLACK));
            Assert.That(read.Name, Is.EqualTo("Releases"));
            Assert.That(read.Enabled, Is.True);
            Assert.That(read.Recipients, Is.Empty);
            Assert.That(read.SecretHint, Is.EqualTo(Hint));
            Assert.That(read.Subscriptions.Select(subscription => subscription.EventType), Is.EqualTo(new[] { NotificationEventType.Execution_run_completed }));
            Assert.That(read.Subscriptions.Select(subscription => subscription.MinFailures), Is.EqualTo(new[] { 2 }));
            Assert.That(read.LockVersion, Is.Zero);
            Assert.That(new ServedJson(ApiClient.Body(response)).Names(), Does.Not.Contain("secret"));
        });
    }

    [Test]
    public async Task Should_ServeTheDelivery_When_TheLeadReadsTheHistory()
    {
        var delivery = await Seed.NotificationDeliveryAsync(world.Acme, channel, OutboxEvents.RunCompleted, Cancellation);

        var response = await Api.NotificationChannels(lead).DeliveriesRawAsync(world.Banking, channel, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var history = ApiClient.Deserialize<List<NotificationDelivery>>(response);
        Assert.That(history.Select(row => row.Id), Is.EqualTo(new[] { delivery }));
        Assert.Multiple(() =>
        {
            Assert.That(history[0].ChannelId, Is.EqualTo(channel));
            Assert.That(history[0].EventType, Is.EqualTo(OutboxEvents.RunCompleted));
            Assert.That(history[0].Status, Is.EqualTo(NotificationDeliveryStatus.SENT));
            Assert.That(history[0].Attempt, Is.EqualTo(1));
            Assert.That(history[0].Error, Is.Null);
        });
    }

    [TestCaseSource(nameof(Reads))]
    public async Task Should_Answer403OnSeeing_When_ATestEngineerReads(ChannelCall call, string operation)
    {
        var response = await call(Api.NotificationChannels(engineer), world.Banking, channel, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"{operation}: {response.Content}");
        Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Is.EqualTo(SeeDetail));
    }

    [TestCaseSource(nameof(Writes))]
    public async Task Should_Answer403OnChanging_When_ATestEngineerWrites(ChannelCall call, string operation)
    {
        var response = await call(Api.NotificationChannels(engineer), world.Banking, channel, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"{operation}: {response.Content}");
        var still = await Api.NotificationChannels(lead).ListRawAsync(world.Banking, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Is.EqualTo(ChangeDetail));
            Assert.That(ApiClient.Deserialize<List<NotificationChannel>>(still).Select(row => row.Name), Is.EqualTo(new[] { "Releases" }));
        });
    }

    [TestCaseSource(nameof(Operations))]
    public async Task Should_Answer404WithNoBody_When_TheProjectIsAnotherClients(ChannelCall call, string operation)
    {
        var response = await call(Api.NotificationChannels(outsider), world.Banking, channel, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{operation}: {response.Content}");
        Assert.That(ApiClient.Body(response), Is.Empty, "no existence oracle");
    }

    [TestCaseSource(nameof(RowOperations))]
    public async Task Should_Answer404_When_TheChannelIsASiblingProjects(ChannelCall call, string operation)
    {
        var response = await call(Api.NotificationChannels(lead), world.Payments, channel, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{operation}: {response.Content}");
    }

    [TestCase("", "SLACK", true, "name")]
    [TestCase("Wishful", "SLACK", false, "secret")]
    [TestCase("Leads", "EMAIL", false, "recipients")]
    [TestCase("Releases", "SLACK", true, "name")]
    public async Task Should_Answer400OnTheField_When_TheChannelIsInvalid(string name, string kind, bool withSecret, string field)
    {
        var body = IntegrationBodies.Channel(name, kind, withSecret ? NotificationInputs.Webhook : null);

        var response = await Api.NotificationChannels(lead).CreateRawAsync(world.Banking, body, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { field }));
    }

    [Test]
    public async Task Should_Answer400OnSubscriptions_When_TheEventIsOneNothingRecords()
    {
        var body = IntegrationBodies.Channel("Wishful")
            .With("subscriptions", new[] { IntegrationBodies.Subscription("work.defect_created") });

        var response = await Api.NotificationChannels(lead).CreateRawAsync(world.Banking, body, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "subscriptions" }));
    }

    [Test]
    public async Task Should_Answer201WithAHintAndNoCredential_When_TheLeadCreates()
    {
        var response = await Api.NotificationChannels(lead).CreateRawAsync(world.Banking, IntegrationBodies.Channel("Nightly"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var created = ApiClient.Deserialize<NotificationChannel>(response);
        var read = await Api.NotificationChannels(lead).GetRawAsync(world.Banking, created.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                ApiClient.Header(response, "Location"),
                Is.EqualTo($"/api/v1/projects/{world.Banking:D}/notification-channels/{created.Id:D}"));
            Assert.That(created.Name, Is.EqualTo("Nightly"));
            Assert.That(created.SecretHint, Is.EqualTo(Hint));
            Assert.That(ApiClient.Body(response).Contains(NotificationInputs.WebhookTail, StringComparison.Ordinal), Is.False, "the create echoed the webhook");
            Assert.That(ApiClient.Body(read).Contains(NotificationInputs.WebhookTail, StringComparison.Ordinal), Is.False, "the read serves the webhook");
            Assert.That(ApiClient.Deserialize<NotificationChannel>(read).Name, Is.EqualTo("Nightly"));
        });
    }

    [Test]
    public async Task Should_KeepTheCredential_When_AnUpdateSendsNone()
    {
        var response = await Api.NotificationChannels(lead).UpdateRawAsync(
            world.Banking, channel, IntegrationBodies.Channel("Release channel", secret: null), "0", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var updated = ApiClient.Deserialize<NotificationChannel>(response);
        Assert.Multiple(() =>
        {
            Assert.That(updated.Name, Is.EqualTo("Release channel"));
            Assert.That(updated.SecretHint, Is.EqualTo(Hint));
            Assert.That(updated.LockVersion, Is.EqualTo(1));
        });
    }

    [TestCase("7", HttpStatusCode.Conflict)]
    [TestCase("abc", HttpStatusCode.BadRequest)]
    public async Task Should_RefuseTheUpdate_When_IfMatchIsNotTheStoredVersion(string ifMatch, HttpStatusCode expected)
    {
        var response = await Api.NotificationChannels(lead).UpdateRawAsync(
            world.Banking, channel, IntegrationBodies.Channel("Release channel", secret: null), ifMatch, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(expected), response.Content);
        var read = await Api.NotificationChannels(lead).GetRawAsync(world.Banking, channel, Cancellation);
        Assert.That(ApiClient.Deserialize<NotificationChannel>(read).Name, Is.EqualTo("Releases"));
    }

    [Test]
    public async Task Should_Answer204AndForgetTheChannel_When_TheLeadDeletes()
    {
        var response = await Api.NotificationChannels(lead).DeleteRawAsync(world.Banking, channel, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var read = await Api.NotificationChannels(lead).GetRawAsync(world.Banking, channel, Cancellation);
        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), read.Content);
    }
}
