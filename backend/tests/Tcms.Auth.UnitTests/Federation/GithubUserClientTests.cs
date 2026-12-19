using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Tcms.Auth.Social;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>Ported from <c>backend/src/test/java/com/tcms/auth/GithubUserClientTest.java</c>.</summary>
[TestFixture]
public sealed class GithubUserClientTests
{
    private const string Exchange = "/login/oauth/access_token";
    private const string Granted = """{"access_token":"gho_granted","token_type":"bearer"}""";

    private static GithubUserClient ClientOver(StubHttp http) =>
        new(
            http,
            Options.Create(new SocialOptions { Github = { WebBaseUrl = new Uri("https://github.test/"), ApiBaseUrl = new Uri("https://api.github.test") } }),
            NullLogger<GithubUserClient>.Instance);

    private static Task<GithubIdentity?> SignInAsync(StubHttp http) =>
        ClientOver(http).IdentityForAsync("gh-client", "gh-secret", "the-code", "https://tcms.test/api/v1/auth/social/callback", CancellationToken.None);

    [Test]
    public async Task Should_AnswerTheNumericIdAndThePrimaryVerifiedAddress_When_GithubAcceptsTheCode()
    {
        using var http = new StubHttp()
            .Json(Exchange, Granted)
            .Json("/user", """{"id":4021,"login":"kim","name":"Kim Ng"}""")
            .Json("/user/emails", """[{"email":"old@acme.test","primary":false,"verified":true},{"email":"kim@acme.test","primary":true,"verified":true}]""");

        var identity = await SignInAsync(http);

        Assert.That(identity, Is.EqualTo(new GithubIdentity("4021", "Kim Ng", "kim@acme.test", true)));
    }

    [Test]
    public async Task Should_SendTheSecretInTheFormAndTheTokenAsBearer_When_SigningIn()
    {
        using var http = new StubHttp().Json(Exchange, Granted).Json("/user", """{"id":1}""").Json("/user/emails", "[]");

        await SignInAsync(http);

        Assert.Multiple(() =>
        {
            Assert.That(http.Sent[0].Uri, Is.EqualTo(new Uri("https://github.test/login/oauth/access_token")), "the web host, slash trimmed");
            Assert.That(http.Sent[0].Body, Does.Contain("client_secret=gh-secret").And.Contain("code=the-code"), "the form");
            Assert.That(http.Sent[1].Authorization, Is.EqualTo("Bearer gho_granted"), "the API read");
        });
    }

    [Test]
    public async Task Should_FallBackToTheLogin_When_TheAccountHasNoName()
    {
        using var http = new StubHttp().Json(Exchange, Granted).Json("/user", """{"id":7,"login":"kim","name":null}""").Json("/user/emails", "[]");

        Assert.That((await SignInAsync(http))?.Name, Is.EqualTo("kim"));
    }

    [Test]
    public async Task Should_SayUnverified_When_ThePrimaryAddressIsUnverified()
    {
        using var http = new StubHttp()
            .Json(Exchange, Granted)
            .Json("/user", """{"id":7}""")
            .Json("/user/emails", """[{"email":"kim@acme.test","primary":true,"verified":false}]""");

        Assert.That((await SignInAsync(http))?.EmailVerified, Is.False);
    }

    [Test]
    public async Task Should_SignInWithoutAnAddress_When_TheEmailsReadFails()
    {
        using var http = new StubHttp().Json(Exchange, Granted).Json("/user", """{"id":7}""").Unreachable("/user/emails");

        var identity = await SignInAsync(http);

        Assert.Multiple(() =>
        {
            Assert.That(identity?.Subject, Is.EqualTo("7"), "still signed in");
            Assert.That(identity?.Email, Is.Null, "no address");
        });
    }

    [TestCase("""{"error":"bad_verification_code"}""")]
    [TestCase("""{"access_token":""}""")]
    [TestCase("""{"access_token":42}""")]
    [TestCase("[]")]
    public async Task Should_Refuse_When_TheExchangeGrantsNoToken(string answer)
    {
        using var http = new StubHttp().Json(Exchange, answer);

        var identity = await SignInAsync(http);

        Assert.Multiple(() =>
        {
            Assert.That(identity, Is.Null);
            Assert.That(http.CallsTo("/user"), Is.Zero, "no read without a token");
        });
    }

    [Test]
    public async Task Should_Refuse_When_TheExchangeFails()
    {
        using var http = new StubHttp().Json(Exchange, "{}", HttpStatusCode.BadGateway);

        Assert.That(await SignInAsync(http), Is.Null);
    }

    [TestCase("""{"login":"kim"}""")]
    [TestCase("""{"id":null}""")]
    [TestCase("""{"id":"  "}""")]
    public async Task Should_Refuse_When_TheUserHasNoId(string user)
    {
        using var http = new StubHttp().Json(Exchange, Granted).Json("/user", user);

        Assert.That(await SignInAsync(http), Is.Null);
    }

    [Test]
    public async Task Should_Refuse_When_TheUserReadIsRefused()
    {
        using var http = new StubHttp().Json(Exchange, Granted).Json("/user", "{}", HttpStatusCode.Unauthorized);

        Assert.That(await SignInAsync(http), Is.Null);
    }
}
