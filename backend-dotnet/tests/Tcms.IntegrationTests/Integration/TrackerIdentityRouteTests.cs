using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Integration;

/// <summary>
/// <c>/me/tracker-identities</c>, both backends (plan 029 D1). The Java is <c>TrackerIdentityController</c>: list <c>:48</c>,
/// connect <c>:64</c>, disconnect <c>:78</c>, test <c>:93</c>. No route here calls a tracker, so <c>test</c> is asked only about an
/// identity it must not find.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class TrackerIdentityRouteTests : BothBackendsTest
{
    private const string Hint = "…ZzZz";

    private IntegrationWorld world = null!;
    private Guid identity;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheEngineersConnection()
    {
        world = await new IntegrationSeeder(Seed).SeedAsync(Cancellation);
        identity = await Seed.TrackerIdentityAsync(world.Acme, world.Engineer, "https://acme.atlassian.net", Hint, Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [TestCase(Method.Get, "")]
    [TestCase(Method.Post, "")]
    [TestCase(Method.Delete, "/00000000-0000-4000-8000-000000000001")]
    [TestCase(Method.Post, "/00000000-0000-4000-8000-000000000001/test")]
    public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string suffix)
    {
        var response = await Api.Operations(string.Empty).SendRawAsync(method, $"/api/v1/me/tracker-identities{suffix}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Should_ListTheCallersOwnWithNoCredential_When_Asked()
    {
        await Seed.TrackerIdentityAsync(world.Acme, world.Lead, "https://other.atlassian.net", "…LeAd", Cancellation);

        var response = await Api.TrackerIdentities(engineer).ListRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var own = ApiClient.Deserialize<List<TrackerIdentity>>(response);
        Assert.That(own.Select(row => row.Id), Is.EqualTo(new[] { identity }));
        var names = new ServedJson(ApiClient.Body(response)).ItemNames();
        Assert.Multiple(() =>
        {
            Assert.That(own[0].Provider, Is.EqualTo(TrackerProvider.JIRA_CLOUD));
            Assert.That(own[0].BaseUrl, Is.EqualTo("https://acme.atlassian.net"));
            Assert.That(own[0].AuthMethod, Is.EqualTo(TrackerIdentityAuthMethod.PAT));
            Assert.That(own[0].SecretHint, Is.EqualTo(Hint));
            Assert.That(own[0].AccountId, Is.EqualTo("seeded@example.test"));
            Assert.That(names, Does.Not.Contain("secret"));
            Assert.That(names, Does.Not.Contain("refreshToken"));
            Assert.That(names, Does.Not.Contain("userId"));
        });
    }

    [Test]
    public async Task Should_Answer201ThenRotateWith200_When_OneHostIsConnectedTwice()
    {
        var created = await Api.TrackerIdentities(lead).ConnectRawAsync(IntegrationBodies.Identity(), Cancellation);
        var rotated = await Api.TrackerIdentities(lead).ConnectRawAsync(IntegrationBodies.Identity(), Cancellation);

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), created.Content);
        Assert.That(rotated.StatusCode, Is.EqualTo(HttpStatusCode.OK), rotated.Content);
        var first = ApiClient.Deserialize<TrackerIdentity>(created);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Header(created, "Location"), Is.EqualTo($"/api/v1/me/tracker-identities/{first.Id:D}"));
            Assert.That(ApiClient.Deserialize<TrackerIdentity>(rotated).Id, Is.EqualTo(first.Id));
            Assert.That(first.SecretHint, Is.EqualTo("…ThIs"));
            Assert.That(ApiClient.Body(created).Contains(IntegrationBodies.TrackerToken, StringComparison.Ordinal), Is.False, "the create echoed the token");
            Assert.That(ApiClient.Body(rotated).Contains(IntegrationBodies.TrackerToken, StringComparison.Ordinal), Is.False, "the rotation echoed the token");
        });
    }

    [TestCase("accountId", null, "accountId")]
    [TestCase("authMethod", "OAUTH", "authMethod")]
    [TestCase("secret", " ", "secret")]
    [TestCase("baseUrl", "http://192.0.2.10", "baseUrl")]
    public async Task Should_Answer400OnTheField_When_TheConnectionIsInvalid(string member, string? value, string field)
    {
        var response = await Api.TrackerIdentities(lead).ConnectRawAsync(IntegrationBodies.Identity().With(member, value), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { field }));
    }

    [Test]
    public async Task Should_Answer204AndForgetTheConnection_When_TheOwnerDisconnects()
    {
        var response = await Api.TrackerIdentities(engineer).DisconnectRawAsync(identity, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var left = await Api.TrackerIdentities(engineer).ListRawAsync(Cancellation);
        Assert.That(ApiClient.Deserialize<List<TrackerIdentity>>(left), Is.Empty);
    }

    [Test]
    public async Task Should_Answer404AndKeepTheRow_When_AColleagueDisconnectsIt()
    {
        var response = await Api.TrackerIdentities(lead).DisconnectRawAsync(identity, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        var left = await Api.TrackerIdentities(engineer).ListRawAsync(Cancellation);
        Assert.That(ApiClient.Deserialize<List<TrackerIdentity>>(left).Select(row => row.Id), Is.EqualTo(new[] { identity }));
    }

    [Test]
    public async Task Should_Answer404_When_AColleagueTestsIt()
    {
        var response = await Api.TrackerIdentities(lead).TestRawAsync(identity, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(ApiClient.Body(response), Is.Empty, "no existence oracle");
    }

    [Test]
    public async Task Should_Answer404_When_AnotherClientAsksForIt()
    {
        var disconnected = await Api.TrackerIdentities(outsider).DisconnectRawAsync(identity, Cancellation);
        var tested = await Api.TrackerIdentities(outsider).TestRawAsync(identity, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(disconnected.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), disconnected.Content);
            Assert.That(tested.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), tested.Content);
        });
    }
}
