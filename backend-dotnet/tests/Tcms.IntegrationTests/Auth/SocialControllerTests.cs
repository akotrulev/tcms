using System.Net;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// The two social controllers over HTTP: the public browser legs answer <c>302</c> whatever happens, the <c>/me</c> legs
/// require the session <c>/auth/**</c> does not. Ported from <c>backend/src/test/java/com/tcms/auth/SocialControllerTest.java</c>.
/// </summary>
/// <remarks>
/// GitHub is configured (<c>gh-client</c>), GitLab is not — on every .NET host and, at the Java gate, on the compose
/// stack (<see cref="SocialSettings"/>; plan 026 D14). Linked identities are seeded as the row
/// <c>SocialIdentityService.link</c> leaves; the passwordless account of the last-credential case is a provisioned
/// administrator whose password is then cleared, so its session comes from a real sign-in.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class SocialControllerTests : BothBackendsTest
{
    private const string Password = "correct-horse-battery";
    private const string GithubAuthorize = "https://github.com/login/oauth/authorize?";

    [Test]
    public async Task Should_AnswerTheConfiguredProvidersToAnyone_When_AskedAnonymously()
    {
        var providers = await Api.Social.ProvidersAsync(HttpStatusCode.OK, Cancellation);

        Assert.That(providers.Providers, Is.EqualTo(new[] { SocialProvider.GITHUB }));
    }

    [Test]
    public async Task Should_SendTheBrowserToGithub_When_GithubIsConfigured()
    {
        var authorize = await Api.Social.AuthorizeAsync("GITHUB", Cancellation);

        Assert.That(authorize.Location, Does.StartWith(GithubAuthorize));
    }

    [Test]
    public async Task Should_SendBothToTheOneFailureLanding_When_TheProviderIsUnconfiguredOrUnknown()
    {
        var unconfigured = await Api.Social.AuthorizeAsync("GITLAB", Cancellation);
        var garbage = await Api.Social.AuthorizeAsync("MYSPACE", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unconfigured.Location, Does.Contain("#error=sso_failed"));
            Assert.That(unconfigured.Location, Is.EqualTo(garbage.Location), "one landing, so the causes look alike");
        });
    }

    [Test]
    public async Task Should_SendTheBrowserToTheFailureLanding_When_TheCallbackStateWasNeverIssued()
    {
        var landing = await Api.Social.CallbackAsync("never-issued", "x", Cancellation);

        Assert.That(landing.Location, Does.Contain("#error=sso_failed"));
    }

    [Test]
    public async Task Should_AnswerUnauthorized_When_TheMeSurfaceIsAskedAnonymously()
    {
        var list = await Api.SocialIdentities(string.Empty).ListRawAsync(Cancellation);
        var link = await Api.SocialIdentities(string.Empty).BeginLinkRawAsync("GITHUB", Cancellation);
        var unlink = await Api.SocialIdentities(string.Empty).UnlinkRawAsync("GITHUB", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "GET /me/social-identities");
            Assert.That(link.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "POST /me/social-identities/GITHUB");
            Assert.That(unlink.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "DELETE /me/social-identities/GITHUB");
        });
    }

    [Test]
    public async Task Should_ListTheCallersIdentities_When_OneIsLinked()
    {
        var account = await Seed.ProvisionedAdminAsync("Soc List", Password, Cancellation);
        await Seed.SocialIdentityAsync(account.UserId, SocialProviderKey.Github, $"soc-gh-list-{Ids.NewId():N}", "gh@test.test", Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var listed = await Api.SocialIdentities(token).ListAsync(HttpStatusCode.OK, Cancellation);

        Assert.That(listed.Identities, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(listed.Identities[0].Provider, Is.EqualTo(SocialProvider.GITHUB));
            Assert.That(listed.Identities[0].EmailAtLink, Is.EqualTo("gh@test.test"));
        });
    }

    [Test]
    public async Task Should_AnswerTheGithubUrl_When_ALinkToGithubBegins()
    {
        var account = await Seed.ProvisionedAdminAsync("Soc Begin", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var redirect = await Api.SocialIdentities(token).BeginLinkAsync("GITHUB", HttpStatusCode.OK, Cancellation);

        Assert.That(redirect.Url, Does.StartWith(GithubAuthorize));
    }

    [TestCase("GITLAB", TestName = "Should_AnswerNotFound_When_ALinkBeginsWithAnUnconfiguredProvider")]
    [TestCase("MYSPACE", TestName = "Should_AnswerNotFound_When_ALinkBeginsWithAnUnknownProvider")]
    public async Task Should_AnswerNotFound_When_ALinkBeginsWithAProviderThatCannotLink(string provider)
    {
        var account = await Seed.ProvisionedAdminAsync("Soc Begin", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var refused = await Api.SocialIdentities(token).BeginLinkRawAsync(provider, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
    }

    [Test]
    public async Task Should_AnswerConflictNamingTheRemedy_When_APasswordlessAccountUnlinksItsLastCredential()
    {
        var account = await Seed.ProvisionedAdminAsync("Soc JIT", Password, Cancellation);
        await Seed.SocialIdentityAsync(account.UserId, SocialProviderKey.Github, $"soc-gh-jit-{Ids.NewId():N}", null, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);
        await Seed.ClearPasswordAsync(account.UserId, Cancellation);

        var refused = await Api.SocialIdentities(token).UnlinkRawAsync("GITHUB", Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        var problem = ApiClient.Deserialize<Problem>(refused);
        Assert.That(problem.Detail, Does.Contain("only way to sign in"));
    }

    [Test]
    public async Task Should_UnlinkIdempotentlyAndRefuseAnUnknownProvider_When_TheCallerUnlinks()
    {
        var account = await Seed.ProvisionedAdminAsync("Soc Unlink", Password, Cancellation);
        await Seed.SocialIdentityAsync(account.UserId, SocialProviderKey.Github, $"soc-gh-unlink-{Ids.NewId():N}", null, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var first = await Api.SocialIdentities(token).UnlinkRawAsync("GITHUB", Cancellation);
        var again = await Api.SocialIdentities(token).UnlinkRawAsync("GITHUB", Cancellation);
        var unknown = await Api.SocialIdentities(token).UnlinkRawAsync("MYSPACE", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "unlinked");
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "already gone is the same end state");
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "MYSPACE");
        });
    }
}
