using Tcms.Auth.Ldap;
using Tcms.Auth.Oidc;
using Tcms.Auth.Social;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>The three federation sections fail start on a value the flows cannot run with.</summary>
[TestFixture]
public sealed class FederationOptionsValidatorTests
{
    [Test]
    public void Should_AcceptTheDefaults_When_NothingIsSet()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new OidcOptionsValidator().Validate(null, new OidcOptions()).Succeeded, Is.True, "oidc");
            Assert.That(new LdapOptionsValidator().Validate(null, new LdapOptions()).Succeeded, Is.True, "ldap");
            Assert.That(new SocialOptionsValidator().Validate(null, new SocialOptions()).Succeeded, Is.True, "social");
        });
    }

    [Test]
    public void Should_NameEveryBadOidcKey_When_SeveralAreWrong()
    {
        var result = new OidcOptionsValidator().Validate(null, new OidcOptions
        {
            ReadTimeout = TimeSpan.Zero,
            ApiBaseUrl = new Uri("/relative", UriKind.Relative),
            SpaBaseUrl = new Uri("relative", UriKind.Relative),
            SpaCallbackPath = "sso/callback",
        });

        Assert.That(result.Failures?.ToList(), Has.Count.EqualTo(4));
    }

    [Test]
    public void Should_Refuse_When_TheDirectoryBoundsAreNotPositive()
    {
        var result = new LdapOptionsValidator().Validate(null, new LdapOptions { BindLockout = TimeSpan.Zero, MaxBindAttempts = 0 });

        Assert.That(result.Failures?.ToList(), Has.Count.EqualTo(2));
    }

    [Test]
    public void Should_Refuse_When_TheTrustedCaFileIsMissing()
    {
        var result = new LdapOptionsValidator().Validate(null, new LdapOptions { TrustedCaFile = "/nonexistent/ca.pem" });

        Assert.That(result.FailureMessage, Does.Contain("TrustedCaFile"));
    }

    [Test]
    public void Should_Refuse_When_AnOidcIssuerIsNotHttps()
    {
        var result = new SocialOptionsValidator().Validate(null, new SocialOptions { Google = { Issuer = new Uri("http://accounts.google.com") } });

        Assert.That(result.FailureMessage, Does.Contain("Google:Issuer"));
    }

    [Test]
    public void Should_Refuse_When_AGithubHostIsRelative()
    {
        var result = new SocialOptionsValidator().Validate(null, new SocialOptions { Github = { ApiBaseUrl = new Uri("api", UriKind.Relative) } });

        Assert.That(result.FailureMessage, Does.Contain("Github:ApiBaseUrl"));
    }
}
