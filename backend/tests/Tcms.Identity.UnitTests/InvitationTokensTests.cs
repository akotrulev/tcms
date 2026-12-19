using System.Security.Cryptography;
using System.Text;

namespace Tcms.Identity.UnitTests;

/// <summary>The secret leaves only in the link; what is stored is its SHA-256, hex, so a database read cannot redeem one.</summary>
[TestFixture]
public sealed class InvitationTokensTests
{
    [Test]
    public void Should_StoreTheSecretsDigestNotTheSecret_When_ATokenIsGenerated()
    {
        var token = InvitationTokens.Generate();

        Assert.Multiple(() =>
        {
            Assert.That(token.Hash, Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token.Secret)))));
            Assert.That(token.Hash, Does.Not.Contain(token.Secret));
            Assert.That(token.Secret, Does.Match("^[A-Za-z0-9_-]{43}$"), "32 random bytes, base64url without padding");
        });
    }

    [Test]
    public void Should_MintADifferentSecret_When_GeneratedTwice()
    {
        var first = InvitationTokens.Generate();
        var second = InvitationTokens.Generate();

        Assert.That(second.Secret, Is.Not.EqualTo(first.Secret));
    }

    [Test]
    public void Should_HashTheSameSecretTheSameWay_When_ALinkIsRedeemed()
    {
        Assert.That(InvitationTokens.Hash("abc"), Is.EqualTo("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"));
    }

    [Test]
    public void Should_KeepTheSecretOutOfItsText_When_ATokenIsLogged()
    {
        var token = InvitationTokens.Generate();

        Assert.That(token.ToString(), Does.Not.Contain(token.Secret));
    }
}
