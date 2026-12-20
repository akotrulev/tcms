using Microsoft.Extensions.Options;

namespace Tcms.Identity.UnitTests;

/// <summary><c>Tcms:Invitation</c> (plan 026 D16): the link is <c>&lt;BaseUrl&gt;&lt;AcceptPath&gt;?token=&lt;secret&gt;</c>, and a bad setting fails start-up.</summary>
[TestFixture]
public sealed class InvitationOptionsTests
{
    private readonly InvitationOptionsValidator validator = new();

    [TestCase("http://localhost:5173", "http://localhost:5173/accept-invitation?token=s3cret")]
    [TestCase("https://tcms.example.com/", "https://tcms.example.com/accept-invitation?token=s3cret")]
    public void Should_JoinOriginPathAndSecret_When_ALinkIsBuilt(string baseUrl, string expected)
    {
        var options = new InvitationOptions { BaseUrl = new Uri(baseUrl) };

        Assert.That(options.AcceptUrl("s3cret"), Is.EqualTo(expected));
    }

    [Test]
    public void Should_DefaultToTheJavasSettings_When_NothingIsConfigured()
    {
        var options = new InvitationOptions();

        Assert.Multiple(() =>
        {
            Assert.That(options.AcceptPath, Is.EqualTo("/accept-invitation"));
            Assert.That(options.Validity, Is.EqualTo(TimeSpan.FromDays(7)));
            Assert.That(options.FromAddress, Is.EqualTo("tcms@localhost"));
            Assert.That(validator.Validate(null, options), Is.EqualTo(ValidateOptionsResult.Success));
        });
    }

    [Test]
    public void Should_RefuseARelativeOrigin_When_TheBaseUrlIsNotAbsolute()
    {
        var result = validator.Validate(null, new InvitationOptions { BaseUrl = new Uri("/spa", UriKind.Relative) });

        Assert.That(result.FailureMessage, Does.Contain("BaseUrl"));
    }

    [Test]
    public void Should_RefuseANonWebScheme_When_TheBaseUrlIsFtp()
    {
        var result = validator.Validate(null, new InvitationOptions { BaseUrl = new Uri("ftp://files.example.com") });

        Assert.That(result.FailureMessage, Does.Contain("BaseUrl"));
    }

    [TestCase("accept-invitation")]
    [TestCase(" ")]
    public void Should_RefuseThePath_When_ItDoesNotStartWithASlash(string acceptPath)
    {
        var result = validator.Validate(null, new InvitationOptions { AcceptPath = acceptPath });

        Assert.That(result.FailureMessage, Does.Contain("AcceptPath"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Should_RefuseTheValidity_When_ItIsNotPositive(int days)
    {
        var result = validator.Validate(null, new InvitationOptions { Validity = TimeSpan.FromDays(days) });

        Assert.That(result.FailureMessage, Does.Contain("Validity"));
    }

    [Test]
    public void Should_RefuseTheSender_When_TheFromAddressIsBlank()
    {
        var result = validator.Validate(null, new InvitationOptions { FromAddress = " " });

        Assert.That(result.FailureMessage, Does.Contain("FromAddress"));
    }
}
