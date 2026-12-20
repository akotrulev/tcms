using Tcms.Auth.Social;
using Tcms.Identity;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>Ported from <c>backend/src/test/java/com/tcms/auth/SocialPropertiesTest.java</c>.</summary>
[TestFixture]
public sealed class SocialOptionsTests
{
    [Test]
    public void Should_OfferNothing_When_NothingIsConfigured() => Assert.That(new SocialOptions().ConfiguredProviders, Is.Empty);

    [TestCase("id", null)]
    [TestCase(null, "secret")]
    [TestCase("id", " ")]
    public void Should_LeaveAProviderOff_When_ItsClientIsHalfFilled(string? clientId, string? secret)
    {
        var options = new SocialOptions { Google = { ClientId = clientId, ClientSecret = secret } };

        Assert.Multiple(() =>
        {
            Assert.That(options.Configured(SocialProviderKey.Google), Is.False, "off");
            Assert.That(options.ClientFor(SocialProviderKey.Google), Is.Null, "no client");
        });
    }

    [Test]
    public void Should_OfferThemInEnumOrder_When_SeveralAreConfigured()
    {
        var options = new SocialOptions
        {
            Google = { ClientId = "g", ClientSecret = "gs" },
            Github = { ClientId = "h", ClientSecret = "hs" },
            Gitlab = { ClientId = "l", ClientSecret = "ls" },
        };

        Assert.That(options.ConfiguredProviders, Is.EqualTo(new[] { SocialProviderKey.Github, SocialProviderKey.Gitlab, SocialProviderKey.Google }));
    }

    [TestCase(SocialProviderKey.Github, "h", "hs")]
    [TestCase(SocialProviderKey.Gitlab, "l", "ls")]
    [TestCase(SocialProviderKey.Google, "g", "gs")]
    public void Should_AnswerTheProvidersOwnClient_When_ItIsConfigured(SocialProviderKey provider, string clientId, string secret)
    {
        var options = new SocialOptions
        {
            Google = { ClientId = "g", ClientSecret = "gs" },
            Github = { ClientId = "h", ClientSecret = "hs" },
            Gitlab = { ClientId = "l", ClientSecret = "ls" },
        };

        Assert.That(options.ClientFor(provider), Is.EqualTo((clientId, secret)));
    }

    [Test]
    public void Should_DefaultToGitlabDotCom_When_NoBaseUrlIsSet() =>
        Assert.That(new SocialOptions().IssuerOf(SocialProviderKey.Gitlab), Is.EqualTo("https://gitlab.com"));

    [Test]
    public void Should_TrimTheTrailingSlash_When_ASelfManagedGitlabIsSet() =>
        Assert.That(
            new SocialOptions { Gitlab = { BaseUrl = new Uri("https://gitlab.acme.test/") } }.IssuerOf(SocialProviderKey.Gitlab),
            Is.EqualTo("https://gitlab.acme.test"));

    [Test]
    public void Should_DefaultToGooglesIssuer_When_NoneIsSet() =>
        Assert.That(new SocialOptions().IssuerOf(SocialProviderKey.Google), Is.EqualTo("https://accounts.google.com"));

    [Test]
    public void Should_NameNoIssuer_When_TheProviderIsGithub() => Assert.That(new SocialOptions().IssuerOf(SocialProviderKey.Github), Is.Null);

    [Test]
    public void Should_DefaultGithubsHosts_When_NoneAreSet()
    {
        var github = new SocialOptions().Github;

        Assert.Multiple(() =>
        {
            Assert.That(github.AuthorizeUrl, Is.EqualTo(new Uri("https://github.com/login/oauth/authorize")));
            Assert.That(github.WebBaseUrl, Is.EqualTo(new Uri("https://github.com")));
            Assert.That(github.ApiBaseUrl, Is.EqualTo(new Uri("https://api.github.com")));
        });
    }

    [TestCase("GITHUB", SocialProviderKey.Github)]
    [TestCase("github", SocialProviderKey.Github)]
    [TestCase("Google", SocialProviderKey.Google)]
    public void Should_ReadTheProvider_When_ThePathNamesIt(string segment, SocialProviderKey expected) =>
        Assert.That(SocialProviders.Parse(segment), Is.EqualTo(expected));

    [TestCase("1")]
    [TestCase("bitbucket")]
    [TestCase("")]
    [TestCase(null)]
    public void Should_ReadNoProvider_When_ThePathNamesNone(string? segment) => Assert.That(SocialProviders.Parse(segment), Is.Null);

    [TestCase(SocialProviderKey.Github, "178e572c-d561-3429-b783-1a8f4c393ec4")]
    [TestCase(SocialProviderKey.Google, "737b3504-1c9d-3d85-8889-1a2b1c304426")]
    [TestCase(SocialProviderKey.Gitlab, "f5a34061-4c9c-3815-afc1-fa5b5844e592")]
    public void Should_MatchJavasNameBasedHandle_When_AProviderIsLogged(SocialProviderKey provider, string javaHandle) =>
        Assert.That(SocialLoginService.LogHandleOf(provider), Is.EqualTo(Guid.Parse(javaHandle)));
}
