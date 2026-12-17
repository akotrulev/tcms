using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Tcms.Auth.Oidc;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>Ported from <c>backend/src/test/java/com/tcms/auth/OidcDiscoveryTest.java</c>.</summary>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class OidcDiscoveryTests
{
    private const string Issuer = "https://idp.acme.test/realms/acme";
    private const string WellKnown = "/realms/acme/.well-known/openid-configuration";

    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));

    private static string Document(string issuer = Issuer, string? jwks = Issuer + "/certs") =>
        $$"""
          {"issuer":"{{issuer}}","authorization_endpoint":"{{Issuer}}/auth","token_endpoint":"{{Issuer}}/token"{{(jwks is null ? "" : $",\"jwks_uri\":\"{jwks}\"")}}}
          """;

    private OidcDiscovery DiscoveryOver(StubHttp http) =>
        new(http, Options.Create(new OidcOptions { DiscoveryTtl = TimeSpan.FromMinutes(15) }), clock, NullLogger<OidcDiscovery>.Instance);

    [Test]
    public async Task Should_AnswerTheFourEndpoints_When_TheIssuerPublishesAConsistentDocument()
    {
        using var http = new StubHttp().Json(WellKnown, Document());

        var document = await DiscoveryOver(http).ForIssuerAsync(Issuer, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(document?.Issuer, Is.EqualTo(Issuer));
            Assert.That(document?.AuthorizationEndpoint, Is.EqualTo(Issuer + "/auth"));
            Assert.That(document?.TokenEndpoint, Is.EqualTo(Issuer + "/token"));
            Assert.That(document?.JwksUri, Is.EqualTo(Issuer + "/certs"));
        });
    }

    [Test]
    public async Task Should_RefuseWithoutAsking_When_TheIssuerIsNotHttps()
    {
        using var http = new StubHttp().Json(WellKnown, Document());

        var document = await DiscoveryOver(http).ForIssuerAsync("http://idp.acme.test/realms/acme", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(document, Is.Null);
            Assert.That(http.Sent, Is.Empty, "nothing fetched over http");
        });
    }

    [Test]
    public async Task Should_RefuseWithoutAsking_When_ThereIsNoIssuer()
    {
        using var http = new StubHttp();

        Assert.That(await DiscoveryOver(http).ForIssuerAsync(null, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task Should_MatchTheIssuer_When_OnlyOneSideHasATrailingSlash()
    {
        using var http = new StubHttp().Json(WellKnown, Document(Issuer + "/"));

        var document = await DiscoveryOver(http).ForIssuerAsync(Issuer + "/", CancellationToken.None);

        Assert.That(document?.Issuer, Is.EqualTo(Issuer));
    }

    [Test]
    public async Task Should_Refuse_When_TheDocumentNamesAnotherIssuer()
    {
        using var http = new StubHttp().Json(WellKnown, Document("https://evil.test/realms/acme"));

        Assert.That(await DiscoveryOver(http).ForIssuerAsync(Issuer, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task Should_Refuse_When_TheDocumentLacksTheJwksUri()
    {
        using var http = new StubHttp().Json(WellKnown, Document(jwks: null));

        Assert.That(await DiscoveryOver(http).ForIssuerAsync(Issuer, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task Should_Refuse_When_TheIssuerAnswersAnError()
    {
        using var http = new StubHttp().Json(WellKnown, "{}", System.Net.HttpStatusCode.InternalServerError);

        Assert.That(await DiscoveryOver(http).ForIssuerAsync(Issuer, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task Should_Refuse_When_TheIssuerIsUnreachable()
    {
        using var http = new StubHttp().Unreachable(WellKnown);

        Assert.That(await DiscoveryOver(http).ForIssuerAsync(Issuer, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task Should_FetchOnce_When_AskedTwiceWithinTheTtl()
    {
        using var http = new StubHttp().Json(WellKnown, Document());
        var discovery = DiscoveryOver(http);

        await discovery.ForIssuerAsync(Issuer, CancellationToken.None);
        clock.Advance(TimeSpan.FromMinutes(14));
        await discovery.ForIssuerAsync(Issuer, CancellationToken.None);

        Assert.That(http.CallsTo(WellKnown), Is.EqualTo(1));
    }

    [Test]
    public async Task Should_FetchAgain_When_TheTtlHasPassed()
    {
        using var http = new StubHttp().Json(WellKnown, Document());
        var discovery = DiscoveryOver(http);

        await discovery.ForIssuerAsync(Issuer, CancellationToken.None);
        clock.Advance(TimeSpan.FromMinutes(16));
        await discovery.ForIssuerAsync(Issuer, CancellationToken.None);

        Assert.That(http.CallsTo(WellKnown), Is.EqualTo(2));
    }

    [Test]
    public async Task Should_NotServeTheStaleDocument_When_TheRefetchFails()
    {
        using var http = new StubHttp().Json(WellKnown, Document());
        var discovery = DiscoveryOver(http);
        await discovery.ForIssuerAsync(Issuer, CancellationToken.None);
        http.Unreachable(WellKnown);
        clock.Advance(TimeSpan.FromMinutes(16));

        Assert.That(await discovery.ForIssuerAsync(Issuer, CancellationToken.None), Is.Null);
    }
}
