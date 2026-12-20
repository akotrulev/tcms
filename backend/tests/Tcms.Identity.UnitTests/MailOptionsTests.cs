using MailKit.Security;
using Microsoft.Extensions.Options;

namespace Tcms.Identity.UnitTests;

/// <summary><c>Tcms:Mail</c>: an absent or blank host is the unconfigured mailer, a supported configuration (plan 026 D16).</summary>
[TestFixture]
public sealed class MailOptionsTests
{
    private readonly MailOptionsValidator validator = new();

    [TestCase(null, false)]
    [TestCase("", false)]
    [TestCase("  ", false)]
    [TestCase("smtp.example.com", true)]
    public void Should_SelectTheRelay_When_AndOnlyWhenAHostIsSet(string? host, bool configured)
    {
        Assert.That(new MailOptions { Host = host }.IsConfigured, Is.EqualTo(configured));
    }

    [TestCase(0)]
    [TestCase(65536)]
    public void Should_RefuseThePort_When_ItIsNoTcpPort(int port)
    {
        var result = validator.Validate(null, new MailOptions { Port = port });

        Assert.That(result.FailureMessage, Does.Contain("Port"));
    }

    [TestCase(1)]
    [TestCase(25)]
    [TestCase(65535)]
    public void Should_AcceptThePort_When_ItIsInRange(int port)
    {
        Assert.That(validator.Validate(null, new MailOptions { Port = port }), Is.EqualTo(ValidateOptionsResult.Success));
    }

    [TestCase(SecureSocketOptions.None)]
    [TestCase(SecureSocketOptions.StartTlsWhenAvailable)]
    public void Should_RefuseTheLogin_When_TheConnectionMayStayPlaintext(SecureSocketOptions security)
    {
        var result = validator.Validate(null, new MailOptions { Username = "relay", Password = "pw", Security = security });

        Assert.That(result.FailureMessage, Does.Contain("plaintext"));
    }

    [Test]
    public void Should_RefuseTheLogin_When_ThePasswordIsMissing()
    {
        var result = validator.Validate(null, new MailOptions { Username = "relay", Security = SecureSocketOptions.StartTls });

        Assert.That(result.FailureMessage, Does.Contain("Password"));
    }

    [TestCase(SecureSocketOptions.StartTls)]
    [TestCase(SecureSocketOptions.SslOnConnect)]
    [TestCase(SecureSocketOptions.Auto)]
    public void Should_AcceptTheLogin_When_TheConnectionIsEncrypted(SecureSocketOptions security)
    {
        var options = new MailOptions { Username = "relay", Password = "pw", Security = security };

        Assert.That(validator.Validate(null, options), Is.EqualTo(ValidateOptionsResult.Success));
    }

    [TestCase(null, false)]
    [TestCase("", false)]
    [TestCase("relay", true)]
    public void Should_LogIn_When_AndOnlyWhenAUsernameIsSet(string? username, bool logsIn)
    {
        Assert.That(new MailOptions { Username = username }.HasCredentials, Is.EqualTo(logsIn));
    }
}
