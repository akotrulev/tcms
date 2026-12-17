using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// Company SSO end to end, over HTTP, against an issuer the test stands up: the authorize redirect and its
/// <c>state</c>/<c>nonce</c>, the attempt and its single claim, the provider's lifecycle inside the company, the token
/// exchange, the JWKS fetch, the signature, the <c>iss</c>/<c>aud</c>/<c>nonce</c> checks, the identity and the session.
/// Ported from <c>backend/src/test/java/com/tcms/auth/SsoFlowIntegrationTest.java</c>.
/// </summary>
/// <remarks>
/// <para>DotnetOnly (plan 026 D14): the Java backend refuses any issuer that is not <c>https</c> at runtime, and the
/// compose stack's JVM cannot be handed this run's certificate root, so no issuer a test stands up is reachable from
/// it. The Java test needed a bean override (<c>LoopbackDiscovery</c>) to run at all. Here the issuer is HTTPS
/// (<see cref="StubOidcIssuer"/>) and the host trusts the run's root, so no gate is stepped around.</para>
/// <para>Driven through the two browser legs rather than <c>SsoLoginService</c>, so the session in the landing's fragment
/// is the whole answer; <c>signedIn.userId()</c> and <c>companyId()</c> are read from it (<c>sub</c>, <c>co</c>) and
/// <c>/me</c>.</para>
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class SsoFlowTests : DotnetOnlyTest
{
    private const string ClientId = "tcms-client";
    private const string Subject = "sub-1";
    private const string AnyCode = "any-code";

    private StubOidcIssuer? issuer;
    private StubOidcIssuer? otherIssuer;
    private ApiClient? api;
    private Guid north;
    private Guid south;
    private Guid kim;
    private string kimEmail = string.Empty;

    private StubOidcIssuer Issuer => issuer ?? throw new InvalidOperationException("StartTheIssuers has not run.");

    private StubOidcIssuer OtherIssuer => otherIssuer ?? throw new InvalidOperationException("StartTheIssuers has not run.");

    private ApiClient Http => api ?? throw new InvalidOperationException("SeedKim has not run.");

    [OneTimeSetUp]
    public async Task StartTheIssuers()
    {
        issuer = await StubOidcIssuer.StartAsync(SuiteSetup.Current.Target, App.Time, Cancellation);
        otherIssuer = await StubOidcIssuer.StartAsync(SuiteSetup.Current.Target, App.Time, Cancellation);
    }

    [OneTimeTearDown]
    public async Task StopTheIssuers()
    {
        if (issuer is not null)
        {
            await issuer.DisposeAsync();
        }

        if (otherIssuer is not null)
        {
            await otherIssuer.DisposeAsync();
        }
    }

    [SetUp]
    public async Task SeedKim()
    {
        api = ApiClient.ForHost(App);
        north = await Seed.CompanyAsync(Cancellation);
        south = await Seed.CompanyAsync(Cancellation);
        kimEmail = $"kim-{Ids.NewId():N}@acme.test";
        kim = await Seed.AccountAsync(kimEmail, "K. Kim", null, Cancellation);
        await Seed.MembershipAsync(north, kim, "K. Kim", MembershipState.Active, Cancellation);
    }

    [TearDown]
    public void CloseTheClient()
    {
        api?.Dispose();
    }

    [Test]
    public async Task Should_LandWithATcmsSessionForTheLinkedAccount_When_TheIssuerSignsTheAttemptsNonce()
    {
        var provider = await Seed.OidcProviderAsync(north, Issuer.Issuer, ClientId, "stub-secret", App.ProviderSecretKey, enabled: true, Cancellation);
        await Seed.UserIdentityAsync(north, kim, provider, Subject, kimEmail, Cancellation);
        var authorize = await Http.Sso.AuthorizeAsync(provider, Cancellation);
        Issuer.WillIssue(ClientId, Subject, kimEmail, true, authorize.QueryValue("nonce"));

        var landing = await Http.Sso.CallbackAsync(authorize.QueryValue("state"), AnyCode, Cancellation);

        var session = landing.Fragment["token"];
        var me = await Http.Me(session).GetAsync(HttpStatusCode.OK, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(me.Id, Is.EqualTo(kim), "the account the identity is linked to");
            Assert.That(SessionTokenForger.SubjectOf(session).CompanyId, Is.EqualTo(north), "the provider's company");
            Assert.That(session, Is.Not.EqualTo("stub"), "a TCMS session, not the issuer's token");
        });
    }

    [Test]
    public async Task Should_LandOnTheFailure_When_TheTokenCarriesAnotherNonce()
    {
        var provider = await Seed.OidcProviderAsync(north, Issuer.Issuer, ClientId, "stub-secret", App.ProviderSecretKey, enabled: true, Cancellation);
        await Seed.UserIdentityAsync(north, kim, provider, Subject, kimEmail, Cancellation);
        var authorize = await Http.Sso.AuthorizeAsync(provider, Cancellation);
        Issuer.WillIssue(ClientId, Subject, kimEmail, true, "a-different-nonce");

        var landing = await Http.Sso.CallbackAsync(authorize.QueryValue("state"), AnyCode, Cancellation);

        Assert.That(landing.Location, Does.EndWith("#error=sso_failed"),
            "the verifier refuses a wrong nonce only if the service hands it the attempt's own (the Java §217 FD-11)");
    }

    [Test]
    public async Task Should_LandOnTheFailure_When_TheTokenNamesAnotherIssuer()
    {
        var provider = await Seed.OidcProviderAsync(north, Issuer.Issuer, ClientId, "stub-secret", App.ProviderSecretKey, enabled: true, Cancellation);
        await Seed.UserIdentityAsync(north, kim, provider, Subject, kimEmail, Cancellation);
        var authorize = await Http.Sso.AuthorizeAsync(provider, Cancellation);
        Issuer.WillIssue(ClientId, Subject, kimEmail, true, authorize.QueryValue("nonce"));
        Issuer.ClaimsToBeFrom(OtherIssuer.Issuer);

        var landing = await Http.Sso.CallbackAsync(authorize.QueryValue("state"), AnyCode, Cancellation);

        Assert.That(landing.Location, Does.EndWith("#error=sso_failed"), "the subject is linked; the iss is not the provider's");
    }

    [Test]
    public async Task Should_LandOnTheFailure_When_TheTokenIsForAnotherAudience()
    {
        var provider = await Seed.OidcProviderAsync(north, Issuer.Issuer, ClientId, "stub-secret", App.ProviderSecretKey, enabled: true, Cancellation);
        await Seed.UserIdentityAsync(north, kim, provider, Subject, kimEmail, Cancellation);
        var authorize = await Http.Sso.AuthorizeAsync(provider, Cancellation);
        Issuer.WillIssue("somebody-elses-client", Subject, kimEmail, true, authorize.QueryValue("nonce"));

        var landing = await Http.Sso.CallbackAsync(authorize.QueryValue("state"), AnyCode, Cancellation);

        Assert.That(landing.Location, Does.EndWith("#error=sso_failed"));
    }

    [Test]
    public async Task Should_LandOnTheFailure_When_TheSameStateIsPresentedTwice()
    {
        var provider = await Seed.OidcProviderAsync(north, Issuer.Issuer, ClientId, "stub-secret", App.ProviderSecretKey, enabled: true, Cancellation);
        await Seed.UserIdentityAsync(north, kim, provider, Subject, kimEmail, Cancellation);
        var authorize = await Http.Sso.AuthorizeAsync(provider, Cancellation);
        Issuer.WillIssue(ClientId, Subject, kimEmail, true, authorize.QueryValue("nonce"));

        var first = await Http.Sso.CallbackAsync(authorize.QueryValue("state"), AnyCode, Cancellation);
        var replay = await Http.Sso.CallbackAsync(authorize.QueryValue("state"), AnyCode, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.Fragment, Does.ContainKey("token"), $"the first presentation: {first.Location}");
            Assert.That(replay.Location, Does.EndWith("#error=sso_failed"),
                "single use, claimed by a conditional update that commits before the token exchange (the Java §217 FD-10)");
        });
    }

    [Test]
    public async Task Should_LandOnTheFailure_When_TheProviderIsDisabledBetweenTheRedirectAndTheCallback()
    {
        var provider = await Seed.OidcProviderAsync(north, Issuer.Issuer, ClientId, "stub-secret", App.ProviderSecretKey, enabled: true, Cancellation);
        await Seed.UserIdentityAsync(north, kim, provider, Subject, kimEmail, Cancellation);
        var authorize = await Http.Sso.AuthorizeAsync(provider, Cancellation);
        Issuer.WillIssue(ClientId, Subject, kimEmail, true, authorize.QueryValue("nonce"));
        await Seed.DisableProviderAsync(north, provider, Cancellation);

        var landing = await Http.Sso.CallbackAsync(authorize.QueryValue("state"), AnyCode, Cancellation);

        Assert.That(landing.Location, Does.EndWith("#error=sso_failed"),
            "the lifecycle is checked inside the company, on the row RLS protects, not on the pre-authentication lookup");
    }

    [Test]
    public async Task Should_SendTheBrowserToTheFailure_When_ADisabledProviderIsAskedToStart()
    {
        var provider = await Seed.OidcProviderAsync(
            north, Issuer.Issuer, ClientId, "stub-secret", App.ProviderSecretKey, enabled: false, Cancellation);

        var authorize = await Http.Sso.AuthorizeAsync(provider, Cancellation);

        Assert.That(authorize.Location, Does.EndWith("#error=sso_failed"));
    }

    [Test]
    public async Task Should_NotReachTheLinkedAccount_When_AnotherCompanysIssuerAssertsTheSameSubject()
    {
        var ours = await Seed.OidcProviderAsync(north, Issuer.Issuer, ClientId, "stub-secret", App.ProviderSecretKey, enabled: true, Cancellation);
        await Seed.UserIdentityAsync(north, kim, ours, Subject, kimEmail, Cancellation);
        var theirs = await Seed.OidcProviderAsync(south, OtherIssuer.Issuer, ClientId, "stub-secret", App.ProviderSecretKey, enabled: true, Cancellation);
        var authorize = await Http.Sso.AuthorizeAsync(theirs, Cancellation);
        OtherIssuer.WillIssue(ClientId, Subject, kimEmail, true, authorize.QueryValue("nonce"));

        var landing = await Http.Sso.CallbackAsync(authorize.QueryValue("state"), AnyCode, Cancellation);

        Assert.That(landing.Location, Does.EndWith("#error=sso_failed"),
            "identity is (company, issuer, subject): another company's issuer asserting sub-1 never resolves to Kim, and with "
            + "no JIT it resolves to nobody");
    }

    [Test]
    public async Task Should_CarryTheSessionInTheFragmentOnly_When_TheSignInLands()
    {
        var provider = await Seed.OidcProviderAsync(north, Issuer.Issuer, ClientId, "stub-secret", App.ProviderSecretKey, enabled: true, Cancellation);
        await Seed.UserIdentityAsync(north, kim, provider, Subject, kimEmail, Cancellation);
        var authorize = await Http.Sso.AuthorizeAsync(provider, Cancellation);
        Issuer.WillIssue(ClientId, Subject, kimEmail, true, authorize.QueryValue("nonce"));

        var landing = await Http.Sso.CallbackAsync(authorize.QueryValue("state"), AnyCode, Cancellation);
        var refused = await Http.Sso.CallbackAsync("never-issued", AnyCode, Cancellation);

        Assert.That(landing.Fragment, Does.ContainKey("token"), landing.Location);
        Assert.Multiple(() =>
        {
            Assert.That(landing.BeforeFragment, Does.Not.Contain(landing.Fragment["token"]),
                "a fragment never reaches a server, an access log or a Referer; a query string would (the Java §217 FD-14)");
            Assert.That(refused.Location, Does.EndWith("#error=sso_failed"), "one opaque marker for every cause (§6r)");
        });
    }
}
