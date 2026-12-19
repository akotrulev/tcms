using System.Text;
using Tcms.Auth.Oidc;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>What the browser legs send: the authorize request, the landings, and the secrets behind them.</summary>
[TestFixture]
public sealed class FlowUrlsTests
{
    private static readonly OidcOptions Options = new()
    {
        ApiBaseUrl = new Uri("https://tcms.acme.test/"),
        SpaBaseUrl = new Uri("https://app.acme.test/"),
    };

    [Test]
    public void Should_MatchRfc7636sExample_When_AChallengeIsDerived() =>
        Assert.That(FlowSecrets.ChallengeFor("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"), Is.EqualTo("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM"));

    [Test]
    public void Should_StoreTheLowercaseHexSha256_When_AStateIsDigested() =>
        Assert.That(FlowSecrets.Digest("abc"), Is.EqualTo("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"));

    [Test]
    public void Should_MintAVerifierInsideRfc7636sLength_When_ATokenIsMinted() =>
        Assert.That(FlowSecrets.NewToken(), Has.Length.EqualTo(43));

    [Test]
    public void Should_BuildTheRedirectUrisFromTheConfiguredOrigin_When_TheOriginHasATrailingSlash()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Options.RedirectUri, Is.EqualTo("https://tcms.acme.test/api/v1/auth/sso/callback"));
            Assert.That(Options.SocialRedirectUri, Is.EqualTo("https://tcms.acme.test/api/v1/auth/social/callback"));
        });
    }

    [Test]
    public void Should_NameNoCause_When_TheFlowFails() =>
        Assert.That(FlowUrls.Failure(Options), Is.EqualTo("https://app.acme.test/sso/callback#error=sso_failed"));

    [Test]
    public void Should_CarryTheSessionInTheFragment_When_TheFlowLands()
    {
        var landing = FlowUrls.Landing(Options, new Session("a.b+c", new DateTimeOffset(2026, 12, 16, 17, 0, 0, TimeSpan.Zero)));

        Assert.That(landing, Is.EqualTo("https://app.acme.test/sso/callback#token=a.b%2Bc&expiresAt=2026-12-16T17%3A00%3A00Z"));
    }

    [Test]
    public void Should_AskForCodeWithStateNonceAndS256_When_AnOidcAuthorizeUrlIsBuilt()
    {
        var url = FlowUrls.OidcAuthorize("https://idp.test/auth", "tcms", Options.RedirectUri, "the-state", "the-nonce", "the-verifier");

        Assert.That(url, Is.EqualTo(
            "https://idp.test/auth?response_type=code&client_id=tcms"
            + "&redirect_uri=https%3A%2F%2Ftcms.acme.test%2Fapi%2Fv1%2Fauth%2Fsso%2Fcallback&scope=openid%20email%20profile"
            + "&state=the-state&nonce=the-nonce&code_challenge=" + FlowSecrets.ChallengeFor("the-verifier") + "&code_challenge_method=S256"));
    }

    [Test]
    public void Should_FormEncodeBeforeJoining_When_TheBasicCredentialIsBuilt() =>
        Assert.That(
            Encoding.UTF8.GetString(Convert.FromBase64String(OidcClient.BasicCredential("tcms app", "s+e/c:r"))),
            Is.EqualTo("tcms+app:s%2Be%2Fc%3Ar"));
}
