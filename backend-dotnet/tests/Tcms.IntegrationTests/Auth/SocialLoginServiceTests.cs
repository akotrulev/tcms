using Microsoft.AspNetCore.Hosting;
using Tcms.Auth;
using Tcms.Identity;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// Social sign-in's orchestration against the real attempt table: two intents, one callback, one refusal. Ported from
/// <c>backend/src/test/java/com/tcms/auth/SocialLoginServiceTest.java</c>; drives <see cref="ISocialLoginService"/> (B4).
/// </summary>
/// <remarks>
/// <para>DotnetOnly with its own host: GitHub and Google configured, GitLab deliberately not
/// (<see cref="SocialSettings.GithubAndGoogle"/>). The Java replaced <c>OidcDiscovery</c>, <c>OidcClient</c>,
/// <c>OidcIdTokenVerifier</c> and <c>GithubUserClient</c> with Mockito beans; here GitHub is <see cref="StubGithub"/> and
/// Google's issuer is <see cref="StubOidcIssuer"/>, both over HTTPS, so the four seams are under test too (plan 026 D14).
/// Google's authorize URL therefore starts at the stub issuer, not the Java's <c>https://google.test</c>.</para>
/// <para>A linked identity is seeded as the row <c>SocialIdentityService.link</c> leaves; an "activated" account is a
/// provisioned administrator (<see cref="Seed.ProvisionedAdminAsync"/>).</para>
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class SocialLoginServiceTests : DotnetOnlyTest
{
    private const string Password = "correct-horse-battery";
    private const string Code = "code";

    private TcmsAppFactory? host;
    private StubGithub? github;
    private StubOidcIssuer? google;

    private FederationFlow Social => new(host ?? throw new InvalidOperationException("StartTheProviders has not run."));

    private StubGithub Github => github ?? throw new InvalidOperationException("StartTheProviders has not run.");

    private StubOidcIssuer Google => google ?? throw new InvalidOperationException("StartTheProviders has not run.");

    private FederationProbe Federation => new(Postgres.OwnerConnectionString);

    [OneTimeSetUp]
    public async Task StartTheProviders()
    {
        host = new TcmsAppFactory(
            Postgres.AppConnectionStringPooled,
            builder =>
            {
                foreach (var (key, value) in SocialSettings.GithubAndGoogle(Github.Origin, Google.Issuer))
                {
                    builder.UseSetting(key, value);
                }
            });
        github = await StubGithub.StartAsync(SuiteSetup.Current.Target, Cancellation);
        google = await StubOidcIssuer.StartAsync(SuiteSetup.Current.Target, host.Time, Cancellation);
        host.Start();
    }

    [OneTimeTearDown]
    public async Task StopTheProviders()
    {
        if (host is not null)
        {
            await host.DisposeAsync();
        }

        if (github is not null)
        {
            await github.DisposeAsync();
        }

        if (google is not null)
        {
            await google.DisposeAsync();
        }
    }

    [Test]
    public async Task Should_BuildNoUrl_When_TheProviderIsNotConfigured()
    {
        var url = await Social.AuthorizeAsync(SocialProviderKey.Gitlab, Cancellation);

        Assert.That(url, Is.Null);
    }

    [Test]
    public async Task Should_AskGithubForTheTwoScopesAndKeepAHashedLoginAttempt_When_GithubAuthorizes()
    {
        var url = BrowserRedirect.To(await Social.AuthorizeAsync(SocialProviderKey.Github, Cancellation));
        var attempt = await Federation.SocialAttemptAsync(SecretMint.HashOf(url.QueryValue("state")), Cancellation);

        Assert.That(attempt, Is.Not.Null, $"no attempt for the state of {url.Location}");
        Assert.Multiple(() =>
        {
            Assert.That(url.Location, Does.StartWith("https://github.com/login/oauth/authorize?"));
            Assert.That(url.QueryValue("client_id"), Is.EqualTo(SocialSettings.GithubClientId));
            Assert.That(url.QueryValue("redirect_uri"), Does.EndWith("/api/v1/auth/social/callback"));
            Assert.That(url.QueryValue("scope"), Is.EqualTo("read:user user:email"));
            Assert.That(attempt?.Intent, Is.EqualTo("LOGIN"));
            Assert.That(attempt?.UserId, Is.Null, "a LOGIN attempt is bound to nobody");
            Assert.That(attempt?.Provider, Is.EqualTo("GITHUB"));
            Assert.That(attempt?.StateHash, Is.Not.EqualTo(url.QueryValue("state")), "the state is stored hashed");
        });
    }

    [Test]
    public async Task Should_BuildAFullOidcRequestWithNonceAndS256_When_GoogleAuthorizes()
    {
        var url = BrowserRedirect.To(await Social.AuthorizeAsync(SocialProviderKey.Google, Cancellation));
        var attempt = await Federation.SocialAttemptAsync(SecretMint.HashOf(url.QueryValue("state")), Cancellation);

        Assert.That(attempt, Is.Not.Null, $"no attempt for the state of {url.Location}");
        Assert.Multiple(() =>
        {
            Assert.That(url.Location, Does.StartWith($"{Google.Issuer}/authorize?"), "the issuer's own authorization endpoint");
            Assert.That(url.QueryValue("response_type"), Is.EqualTo("code"));
            Assert.That(url.QueryValue("client_id"), Is.EqualTo(SocialSettings.GoogleClientId));
            Assert.That(url.QueryValue("code_challenge_method"), Is.EqualTo("S256"));
            Assert.That(url.Query, Does.ContainKey("code_challenge"));
            Assert.That(attempt?.Intent, Is.EqualTo("LOGIN"));
            Assert.That(attempt?.Nonce, Is.EqualTo(url.QueryValue("nonce")));
        });
    }

    [Test]
    public async Task Should_BindTheAttemptToTheCaller_When_ALinkBegins()
    {
        var account = await Seed.ProvisionedAdminAsync("SLT Linker", Password, Cancellation);

        var url = BrowserRedirect.To(await Social.BeginLinkAsync(SocialProviderKey.Github, account.UserId, Cancellation));
        var attempt = await Federation.SocialAttemptAsync(SecretMint.HashOf(url.QueryValue("state")), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(attempt?.Intent, Is.EqualTo("LINK"), url.Location);
            Assert.That(attempt?.UserId, Is.EqualTo(account.UserId));
        });
    }

    [TestCase("never-issued", Code, TestName = "Should_Fail_When_TheStateWasNeverIssued")]
    [TestCase(null, Code, TestName = "Should_Fail_When_ThereIsNoState")]
    [TestCase("state", null, TestName = "Should_Fail_When_ThereIsNoCode")]
    public async Task Should_Fail_When_TheCallbackCarriesNoUsableState(string? state, string? code)
    {
        var outcome = await Social.CallbackAsync(state, code, Cancellation);

        Assert.That(outcome, Is.InstanceOf<SocialLoginOutcome.Failed>());
    }

    [Test]
    public async Task Should_FailTheSecondPresentation_When_TheSameStateComesBack()
    {
        var subject = StubGithub.NewSubject();
        var account = await Seed.ProvisionedAdminAsync("SLT Replay", Password, Cancellation);
        await Seed.SocialIdentityAsync(account.UserId, SocialProviderKey.Github, subject, $"{subject}@social.test", Cancellation);
        Github.WillAssert(subject, "Somebody", $"{subject}@github.test");
        var url = BrowserRedirect.To(await Social.AuthorizeAsync(SocialProviderKey.Github, Cancellation));

        var first = await Social.CallbackAsync(url.QueryValue("state"), Code, Cancellation);
        var replay = await Social.CallbackAsync(url.QueryValue("state"), Code, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.InstanceOf<SocialLoginOutcome.LoggedIn>(), "the first presentation");
            Assert.That(replay, Is.InstanceOf<SocialLoginOutcome.Failed>(), "consume claims the row exactly once");
        });
    }

    [Test]
    public async Task Should_SignInToTheDefaultCompany_When_ALoginNamesALinkedSubject()
    {
        var subject = StubGithub.NewSubject();
        var account = await Seed.ProvisionedAdminAsync("SLT Login", Password, Cancellation);
        await Seed.SocialIdentityAsync(account.UserId, SocialProviderKey.Github, subject, $"{subject}@social.test", Cancellation);
        Github.WillAssert(subject, "Somebody", $"{subject}@github.test");
        var url = BrowserRedirect.To(await Social.AuthorizeAsync(SocialProviderKey.Github, Cancellation));

        var outcome = await Social.CallbackAsync(url.QueryValue("state"), Code, Cancellation);

        Assert.That(outcome, Is.InstanceOf<SocialLoginOutcome.LoggedIn>());
        var signedIn = ((SocialLoginOutcome.LoggedIn)outcome).SignedIn;
        Assert.Multiple(() =>
        {
            Assert.That(signedIn.UserId, Is.EqualTo(account.UserId));
            Assert.That(signedIn.CompanyId, Is.EqualTo(account.CompanyId));
            Assert.That(signedIn.SessionToken, Is.Not.Empty);
        });
    }

    [Test]
    public async Task Should_FailAndNeverProvision_When_ALoginNamesAnUnknownSubject()
    {
        var subject = StubGithub.NewSubject();
        Github.WillAssert(subject, "Somebody", $"{subject}@github.test");
        var url = BrowserRedirect.To(await Social.AuthorizeAsync(SocialProviderKey.Github, Cancellation));

        var outcome = await Social.CallbackAsync(url.QueryValue("state"), Code, Cancellation);

        var provisioned = await Federation.AccountExistsAsync($"{subject}@github.test", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.InstanceOf<SocialLoginOutcome.Failed>());
            Assert.That(provisioned, Is.False, "no account was made");
        });
    }

    [Test]
    public async Task Should_ExchangeVerifyAndSignIn_When_GoogleSignsTheAttemptsNonce()
    {
        var subject = $"goog-{Ids.NewId():N}";
        var account = await Seed.ProvisionedAdminAsync("SLT Google", Password, Cancellation);
        await Seed.SocialIdentityAsync(account.UserId, SocialProviderKey.Google, subject, account.Email, Cancellation);
        var url = BrowserRedirect.To(await Social.AuthorizeAsync(SocialProviderKey.Google, Cancellation));
        Google.WillIssue(SocialSettings.GoogleClientId, subject, account.Email, true, url.QueryValue("nonce"));

        var outcome = await Social.CallbackAsync(url.QueryValue("state"), Code, Cancellation);

        Assert.That(outcome, Is.InstanceOf<SocialLoginOutcome.LoggedIn>(), "the OIDC leg rides discovery, the exchange and the verifier");
    }

    [Test]
    public async Task Should_LinkAndAnswerLinked_When_ALinkCallbackCompletes()
    {
        var subject = StubGithub.NewSubject();
        var account = await Seed.ProvisionedAdminAsync("SLT Link", Password, Cancellation);
        Github.WillAssert(subject, "Somebody", $"{subject}@github.test");
        var url = BrowserRedirect.To(await Social.BeginLinkAsync(SocialProviderKey.Github, account.UserId, Cancellation));

        var outcome = await Social.CallbackAsync(url.QueryValue("state"), Code, Cancellation);

        var identities = await Federation.SocialIdentitiesOfAsync(account.UserId, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.EqualTo(new SocialLoginOutcome.Linked(SocialProviderKey.Github)));
            Assert.That(identities, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_FailAndLinkNothing_When_TheSubjectIsAlreadyAnotherAccounts()
    {
        var subject = StubGithub.NewSubject();
        var owner = await Seed.ProvisionedAdminAsync("SLT Owner", Password, Cancellation);
        var thief = await Seed.ProvisionedAdminAsync("SLT Thief", Password, Cancellation);
        await Seed.SocialIdentityAsync(owner.UserId, SocialProviderKey.Github, subject, $"{subject}@social.test", Cancellation);
        Github.WillAssert(subject, "Somebody", $"{subject}@github.test");
        var url = BrowserRedirect.To(await Social.BeginLinkAsync(SocialProviderKey.Github, thief.UserId, Cancellation));

        var outcome = await Social.CallbackAsync(url.QueryValue("state"), Code, Cancellation);

        var thiefs = await Federation.SocialIdentitiesOfAsync(thief.UserId, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.InstanceOf<SocialLoginOutcome.Failed>());
            Assert.That(thiefs, Is.Empty, "nothing linked to the second account");
        });
    }

    [Test]
    public async Task Should_PutEveryLandingInTheFragment_When_TheLandingsAreBuilt()
    {
        var failure = await Social.FailureUrlAsync();
        var linked = await Social.LinkedUrlAsync(SocialProviderKey.Github);

        Assert.Multiple(() =>
        {
            Assert.That(failure, Does.Contain("#error=sso_failed"), "one opaque failure");
            Assert.That(failure, Does.Not.Contain("?error"), "never in the query");
            Assert.That(linked, Does.Contain("#linked=GITHUB"));
        });
    }
}
