using System.Text;
using Tcms.Integration.GitHub;

namespace Tcms.Integration.UnitTests.GitHub;

/// <summary>
/// <c>X-Hub-Signature-256</c> over the raw body. The first row is the example GitHub documents
/// (docs.github.com, "Validating webhook deliveries").
/// </summary>
[TestFixture]
public sealed class GitHubSignatureTests
{
    private const string Secret = "It's a Secret to Everybody";
    private const string Payload = "Hello, World!";
    private const string Documented = "sha256=757107ea0eb2509fc211221cce984b8a37570b6d7586c22c46f4379c8b043e17";

    private static byte[] Body => Encoding.UTF8.GetBytes(Payload);

    [Test]
    public void Should_ComputeTheDocumentedSignature_When_TheSecretAndBodyAreGitHubsExample()
    {
        Assert.That(GitHubSignature.Of(Secret, Body), Is.EqualTo(Documented));
    }

    [Test]
    public void Should_AcceptTheDocumentedSignature()
    {
        Assert.That(GitHubSignature.IsValid(Secret, Body, Documented), Is.True);
    }

    [TestCase(null, "no header")]
    [TestCase("", "an empty header")]
    [TestCase("757107ea0eb2509fc211221cce984b8a37570b6d7586c22c46f4379c8b043e17", "no sha256= prefix")]
    [TestCase("sha1=757107ea0eb2509fc211221cce984b8a37570b6d7586c22c46f4379c8b043e17", "another algorithm")]
    [TestCase("sha256=757107ea0eb2509fc211221cce984b8a37570b6d7586c22c46f4379c8b043e1", "one character short")]
    [TestCase("sha256=757107ea0eb2509fc211221cce984b8a37570b6d7586c22c46f4379c8b043e170", "one character long")]
    [TestCase("sha256=757107EA0EB2509FC211221CCE984B8A37570B6D7586C22C46F4379C8B043E17", "upper-case hex, compared as sent")]
    [TestCase("sha256=zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz", "not hex")]
    [TestCase("SHA256=757107ea0eb2509fc211221cce984b8a37570b6d7586c22c46f4379c8b043e17", "the prefix in upper case")]
    [TestCase("sha256=757107ea0eb2509fc211221cce984b8a37570b6d7586c22c46f4379c8b043e18", "the last digit changed")]
    public void Should_Refuse_When_TheHeaderIsNotTheLowerCaseHmac(string? header, string reason)
    {
        Assert.That(GitHubSignature.IsValid(Secret, Body, header), Is.False, reason);
    }

    [Test]
    public void Should_Refuse_When_TheBodyWasAltered()
    {
        Assert.That(GitHubSignature.IsValid(Secret, Encoding.UTF8.GetBytes(Payload + " "), Documented), Is.False);
    }

    [Test]
    public void Should_Refuse_When_AnotherSecretSigned()
    {
        Assert.That(GitHubSignature.IsValid("another secret", Body, Documented), Is.False);
    }

    [Test]
    public void Should_Refuse_When_TheHeaderHoldsNonAsciiText()
    {
        Assert.That(GitHubSignature.IsValid(Secret, Body, "sha256=é" + Documented["sha256=".Length..]), Is.False);
    }
}
