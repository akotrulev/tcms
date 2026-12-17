namespace Tcms.Identity.UnitTests;

/// <summary>The digest a presented API token is looked up by, and the shape check before it.</summary>
[TestFixture]
public sealed class ApiTokenSecretsTests
{
    [Test]
    public void Should_DigestAsLowercaseHexSha256_When_ASecretIsPresented()
    {
        Assert.That(ApiTokenSecrets.Hash("tcms_abc"), Is.EqualTo("4a6b6cdc5f2760b89daa090287023aad4d2e665ff440058aa9ec87a79c62cc06"));
    }

    [TestCase("tcms_abc", true)]
    [TestCase("TCMS_abc", false)]
    [TestCase("eyJhbGciOiJIUzI1NiJ9.e30.x", false)]
    [TestCase(null, false)]
    public void Should_RecogniseOnlyOurPrefix_When_ACredentialIsPresented(string? presented, bool ours)
    {
        Assert.That(ApiTokenSecrets.LooksLikeApiToken(presented), Is.EqualTo(ours));
    }
}
