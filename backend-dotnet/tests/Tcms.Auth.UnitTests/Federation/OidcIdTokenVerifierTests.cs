using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.Tokens;
using Tcms.Auth.Oidc;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>
/// Ported from <c>backend/src/test/java/com/tcms/auth/OidcIdTokenVerifierTest.java</c>: each check the flow's security
/// rests on, refused by the verifier's own parameters, over a locally generated key.
/// </summary>
[TestFixture]
public sealed class OidcIdTokenVerifierTests
{
    private const string JwksPath = "/realms/acme/certs";
    private const string JwksUri = IdTokens.Issuer + "/certs";

    private static readonly OidcExpectation Expected = new(Guid.Empty, IdTokens.Issuer, IdTokens.ClientId, JwksUri, IdTokens.Nonce);

    private readonly FakeTimeProvider clock = new(IdTokens.Now);
    private readonly IdTokens tokens = new();

    [OneTimeTearDown]
    public void DropTheKey() => tokens.Dispose();

    private OidcIdTokenVerifier VerifierOver(StubHttp http) => new(http, clock, NullLogger<OidcIdTokenVerifier>.Instance);

    private Task<Microsoft.IdentityModel.JsonWebTokens.JsonWebToken?> VerifyLocally(string? idToken)
    {
        using var http = new StubHttp();
        return VerifierOver(http).VerifyWithAsync([tokens.Key], Expected, idToken);
    }

    [Test]
    public async Task Should_AcceptTheToken_When_EveryCheckHolds()
    {
        var verified = await VerifyLocally(tokens.Mint());

        Assert.That(verified?.Subject, Is.EqualTo("kim-at-acme"));
    }

    [Test]
    public async Task Should_Refuse_When_TheTokenNamesAnotherIssuer() =>
        Assert.That(await VerifyLocally(tokens.Mint(issuer: "https://evil.test/realms/acme")), Is.Null);

    [Test]
    public async Task Should_Refuse_When_TheTokenIsForAnotherClient() =>
        Assert.That(await VerifyLocally(tokens.Mint(audience: "another-client")), Is.Null);

    [Test]
    public async Task Should_Refuse_When_TheTokenHasNoAudience() =>
        Assert.That(await VerifyLocally(tokens.Mint(audience: null)), Is.Null);

    [Test]
    public async Task Should_Refuse_When_TheTokenCarriesAnotherNonce() =>
        Assert.That(await VerifyLocally(tokens.Mint(nonce: "someone-elses")), Is.Null);

    [Test]
    public async Task Should_Refuse_When_TheTokenCarriesNoNonce() =>
        Assert.That(await VerifyLocally(tokens.Mint(nonce: null)), Is.Null);

    [Test]
    public async Task Should_Refuse_When_TheTokenExpiredBeyondTheSkew() =>
        Assert.That(await VerifyLocally(tokens.Mint(expiresIn: -OidcIdTokenVerifier.ClockSkew - TimeSpan.FromSeconds(1))), Is.Null);

    [Test]
    public async Task Should_Accept_When_TheTokenExpiredWithinTheSkew() =>
        Assert.That(await VerifyLocally(tokens.Mint(expiresIn: TimeSpan.FromSeconds(-30))), Is.Not.Null);

    [Test]
    public async Task Should_Refuse_When_TheTokenIsNotYetValidBeyondTheSkew() =>
        Assert.That(
            await VerifyLocally(tokens.Mint(notBeforeIn: OidcIdTokenVerifier.ClockSkew + TimeSpan.FromSeconds(1), expiresIn: TimeSpan.FromMinutes(10))),
            Is.Null);

    [Test]
    public async Task Should_Refuse_When_AnotherKeySignedIt()
    {
        using var stranger = new IdTokens();

        Assert.That(await VerifyLocally(stranger.Mint()), Is.Null);
    }

    [Test]
    public async Task Should_Refuse_When_TheTokenIsSignedWithASharedSecret()
    {
        var secret = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(new string('s', 64))) { KeyId = "k1" };

        Assert.That(await VerifyLocally(tokens.Mint(signing: new SigningCredentials(secret, SecurityAlgorithms.HmacSha256))), Is.Null);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not-a-jwt")]
    public async Task Should_Refuse_When_TheTokenIsMissingOrMalformed(string? idToken) =>
        Assert.That(await VerifyLocally(idToken), Is.Null);

    [Test]
    public async Task Should_FetchTheKeysOnce_When_TwoTokensComeFromOneConfiguration()
    {
        using var http = new StubHttp().Json(JwksPath, tokens.Jwks);
        var verifier = VerifierOver(http);

        var first = await verifier.VerifyAsync(Expected, tokens.Mint(), CancellationToken.None);
        var second = await verifier.VerifyAsync(Expected, tokens.Mint(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.Null, "first");
            Assert.That(second, Is.Not.Null, "second");
            Assert.That(http.CallsTo(JwksPath), Is.EqualTo(1), "one fetch");
        });
    }

    [Test]
    public async Task Should_CacheKeysPerConfiguration_When_TheClientIdChanges()
    {
        using var http = new StubHttp().Json(JwksPath, tokens.Jwks);
        var verifier = VerifierOver(http);

        await verifier.VerifyAsync(Expected, tokens.Mint(), CancellationToken.None);
        await verifier.VerifyAsync(Expected with { ClientId = "edited-client" }, tokens.Mint(audience: "edited-client"), CancellationToken.None);

        Assert.That(verifier.CachedConfigurations, Is.EqualTo(2));
    }

    [Test]
    public async Task Should_RefetchOnce_When_TheIssuerRotatedItsKey()
    {
        using var rotated = new IdTokens("k2");
        using var http = new StubHttp().Json(JwksPath, tokens.Jwks);
        var verifier = VerifierOver(http);
        await verifier.VerifyAsync(Expected, tokens.Mint(), CancellationToken.None);
        http.Json(JwksPath, rotated.Jwks);

        var verified = await verifier.VerifyAsync(Expected, rotated.Mint(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(verified, Is.Not.Null, "verified by the rotated key");
            Assert.That(http.CallsTo(JwksPath), Is.EqualTo(2), "one refetch");
        });
    }

    [Test]
    public async Task Should_Refuse_When_TheKeysAreUnreachable()
    {
        using var http = new StubHttp().Json(JwksPath, "{}", HttpStatusCode.ServiceUnavailable);

        Assert.That(await VerifierOver(http).VerifyAsync(Expected, tokens.Mint(), CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task Should_RefuseWithoutFetching_When_ThereIsNoToken()
    {
        using var http = new StubHttp().Json(JwksPath, tokens.Jwks);

        var verified = await VerifierOver(http).VerifyAsync(Expected, " ", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(verified, Is.Null);
            Assert.That(http.Sent, Is.Empty);
        });
    }
}
