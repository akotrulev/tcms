namespace Tcms.Identity.UnitTests.Federation;

/// <summary><c>Tcms:Auth:ProviderSecretKey</c> is required, base64, and 32 bytes: no default, no other length.</summary>
[TestFixture]
public sealed class ProviderSecretOptionsValidatorTests
{
    private static string ValidKey => Convert.ToBase64String(new byte[32]);

    [Test]
    public void Should_Accept_When_TheKeyIsThirtyTwoBase64Bytes() =>
        Assert.That(new ProviderSecretOptionsValidator().Validate(null, new ProviderSecretOptions { ProviderSecretKey = ValidKey }).Succeeded, Is.True);

    [TestCase("", "is required")]
    [TestCase("   ", "is required")]
    [TestCase("not base64!", "must be base64")]
    [TestCase("AAAAAAAAAAAAAAAAAAAAAA==", "exactly 32 bytes, was 16")]
    public void Should_RefuseStartNamingTheRemedy_When_TheKeyIsUnusable(string key, string reason)
    {
        var result = new ProviderSecretOptionsValidator().Validate(null, new ProviderSecretOptions { ProviderSecretKey = key });

        Assert.Multiple(() =>
        {
            Assert.That(result.FailureMessage, Does.Contain(reason), "the reason");
            Assert.That(result.FailureMessage, Does.Contain("Tcms__Auth__ProviderSecretKey"), "the remedy");
        });
    }
}
