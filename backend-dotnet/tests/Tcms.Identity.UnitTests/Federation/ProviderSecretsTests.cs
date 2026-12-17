using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Tcms.Identity.UnitTests.Federation;

/// <summary>
/// The Java <c>ProviderSecrets</c>' rules, which had no unit test of their own: AES-256-GCM, stored as 12-byte nonce ‖
/// ciphertext ‖ 16-byte tag, so a row the Java sealed opens here.
/// </summary>
[TestFixture]
public sealed class ProviderSecretsTests
{
    private static readonly byte[] KeyBytes = [.. Enumerable.Range(1, 32).Select(value => (byte)value)];

    private static ProviderSecrets SecretsUnder(byte[] key) =>
        new(Options.Create(new ProviderSecretOptions { ProviderSecretKey = Convert.ToBase64String(key) }));

    [Test]
    public void Should_OpenWhatItSealed_When_TheKeyIsUnchanged()
    {
        var secrets = SecretsUnder(KeyBytes);

        Assert.That(secrets.Open(secrets.Seal("client-secret-ü")), Is.EqualTo("client-secret-ü"));
    }

    [Test]
    public void Should_OpenTheJavaLayout_When_ARowWasSealedElsewhere()
    {
        var nonce = new byte[12];
        var clear = Encoding.UTF8.GetBytes("bind-password");
        var cipher = new byte[clear.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(KeyBytes, 16))
        {
            aes.Encrypt(nonce, clear, cipher, tag);
        }

        Assert.That(SecretsUnder(KeyBytes).Open([.. nonce, .. cipher, .. tag]), Is.EqualTo("bind-password"));
    }

    [Test]
    public void Should_UseAFreshNonce_When_TheSameSecretIsSealedTwice()
    {
        var secrets = SecretsUnder(KeyBytes);
        var first = secrets.Seal("same");

        var second = secrets.Seal("same");

        Assert.That(second, Is.Not.EqualTo(first));
    }

    [Test]
    public void Should_LayOutNonceCipherAndTag_When_Sealing() =>
        Assert.That(SecretsUnder(KeyBytes).Seal("abc"), Has.Length.EqualTo(12 + 3 + 16));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_StoreNothing_When_TheSecretIsBlank(string? secret) => Assert.That(SecretsUnder(KeyBytes).Seal(secret), Is.Null);

    [Test]
    public void Should_OpenNothing_When_NothingIsStored() => Assert.That(SecretsUnder(KeyBytes).Open(null), Is.Null);

    [Test]
    public void Should_RefuseWithoutTheValue_When_TheKeyChanged()
    {
        var sealedUnderOld = SecretsUnder(KeyBytes).Seal("rotated-away");
        var newKey = KeyBytes.Reverse().ToArray();

        var refused = Assert.Throws<InvalidOperationException>(() => SecretsUnder(newKey).Open(sealedUnderOld));

        Assert.That(refused?.Message, Does.Not.Contain("rotated-away"));
    }

    [Test]
    public void Should_Refuse_When_TheRowIsTooShortForANonceAndATag() =>
        Assert.Throws<InvalidOperationException>(() => SecretsUnder(KeyBytes).Open(new byte[27]));
}
