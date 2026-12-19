using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Tcms.Auth.Oidc;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>The back channel: a code out, an <c>id_token</c> back, the secret in the header.</summary>
[TestFixture]
public sealed class OidcClientTests
{
    private const string TokenPath = "/realms/acme/token";
    private const string TokenEndpoint = "https://idp.acme.test" + TokenPath;

    private static Task<string?> ExchangeAsync(StubHttp http, string? secret = "the-secret") =>
        new OidcClient(http, NullLogger<OidcClient>.Instance)
            .ExchangeAsync(TokenEndpoint, "tcms", secret, "the-code", "https://tcms.test/cb", "the-verifier", CancellationToken.None);

    [Test]
    public async Task Should_AnswerTheIdToken_When_TheIssuerGrantsOne()
    {
        using var http = new StubHttp().Json(TokenPath, """{"access_token":"a","id_token":"h.p.s"}""");

        Assert.That(await ExchangeAsync(http), Is.EqualTo("h.p.s"));
    }

    [Test]
    public async Task Should_SendTheSecretAsBasicAndTheVerifierInTheForm_When_Exchanging()
    {
        using var http = new StubHttp().Json(TokenPath, """{"id_token":"h.p.s"}""");

        await ExchangeAsync(http);

        Assert.Multiple(() =>
        {
            Assert.That(http.Sent[0].Authorization, Is.EqualTo("Basic " + OidcClient.BasicCredential("tcms", "the-secret")), "header");
            Assert.That(http.Sent[0].Body, Does.Contain("code_verifier=the-verifier").And.Not.Contain("the-secret"), "form");
        });
    }

    [Test]
    public async Task Should_SendNoAuthorization_When_TheClientIsPublic()
    {
        using var http = new StubHttp().Json(TokenPath, """{"id_token":"h.p.s"}""");

        await ExchangeAsync(http, secret: null);

        Assert.That(http.Sent[0].Authorization, Is.Null);
    }

    [TestCase("""{"access_token":"a"}""")]
    [TestCase("""{"id_token":""}""")]
    [TestCase("""{"id_token":7}""")]
    [TestCase("[]")]
    public async Task Should_AnswerNothing_When_TheGrantHasNoIdToken(string answer)
    {
        using var http = new StubHttp().Json(TokenPath, answer);

        Assert.That(await ExchangeAsync(http), Is.Null);
    }

    [Test]
    public async Task Should_AnswerNothing_When_TheIssuerRefusesTheCode()
    {
        using var http = new StubHttp().Json(TokenPath, """{"error":"invalid_grant"}""", HttpStatusCode.BadRequest);

        Assert.That(await ExchangeAsync(http), Is.Null);
    }

    [Test]
    public async Task Should_AnswerNothing_When_TheIssuerIsUnreachable()
    {
        using var http = new StubHttp().Unreachable(TokenPath);

        Assert.That(await ExchangeAsync(http), Is.Null);
    }
}
