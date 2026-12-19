using System.Text;
using Microsoft.Extensions.Options;

namespace Tcms.Integration.UnitTests;

/// <summary>The Java <c>CredentialProtectionTest</c>: the cipher, the key it accepts, the hint and the redaction.</summary>
[TestFixture]
public sealed class CredentialProtectionTests
{
    private const string Webhook = "https://hooks.slack.com/services/T00000000/B00000000/XyZ1aBcDeFgHiJkLmNoPqRsT";

    private static SecretCipher Cipher(string key = "unit-test-key-of-thirty-two-byte") =>
        new(Options.Create(new IntegrationOptions { SecretKey = Base64(key) }));

    private static string Base64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    [Test]
    public void Should_ReturnTheValue_When_ItSurvivesARoundTrip() =>
        Assert.That(Cipher().Decrypt(Cipher().Encrypt(Webhook)), Is.EqualTo(Webhook));

    [Test]
    public void Should_StoreNonceCiphertextAndTag_When_AValueIsSealed()
    {
        var stored = Cipher().Encrypt(Webhook);
        var text = Encoding.Latin1.GetString(stored);

        Assert.Multiple(() =>
        {
            Assert.That(stored, Has.Length.EqualTo(12 + Webhook.Length + 16));
            Assert.That(text, Does.Not.Contain("hooks.slack.com").And.Not.Contain("XyZ1aBcDeFgHiJkLmNoPqRsT").And.Not.Contain("https"));
        });
    }

    [Test]
    public void Should_GiveDifferentBytes_When_TheSameValueIsSealedTwice()
    {
        var cipher = Cipher();
        var first = cipher.Encrypt(Webhook);

        var second = cipher.Encrypt(Webhook);

        Assert.That(second, Is.Not.EqualTo(first));
    }

    [Test]
    public void Should_Refuse_When_TheStoredValueWasAltered()
    {
        var stored = Cipher().Encrypt(Webhook);
        stored[^1] ^= 0x01;

        Assert.That(
            () => Cipher().Decrypt(stored),
            Throws.InvalidOperationException.With.Message.Contains("could not be decrypted"));
    }

    [Test]
    public void Should_NameNoValue_When_AnotherKeyCannotOpenIt()
    {
        var stored = Cipher().Encrypt(Webhook);

        var failure = Assert.Throws<InvalidOperationException>(() => Cipher("a-different-key-of-thirty-two-by").Decrypt(stored));

        Assert.That(failure?.Message, Does.Not.Contain("hooks.slack.com"));
    }

    [Test]
    public void Should_Refuse_When_TheStoredValueIsTooShortToHoldANonceAndATag() =>
        Assert.That(() => Cipher().Decrypt(new byte[27]), Throws.InvalidOperationException.With.Message.Contains("too short"));

    [TestCase("c2l4dGVlbi1ieXRlc2tleQ==", "32 bytes")]
    [TestCase("not base64 at all !!", "Base64")]
    [TestCase(" ", "TCMS_INTEGRATION_SECRET_KEY")]
    public void Should_RefuseTheKey_When_ItIsNotThirtyTwoBytesOfBase64(string key, string said)
    {
        var result = new IntegrationOptionsValidator().Validate(null, new IntegrationOptions { SecretKey = key });

        Assert.Multiple(() =>
        {
            Assert.That(result.Failed, Is.True);
            Assert.That(result.FailureMessage, Does.Contain(said));
        });
    }

    [Test]
    public void Should_AcceptTheKey_When_ItDecodesToThirtyTwoBytes() =>
        Assert.That(
            new IntegrationOptionsValidator()
                .Validate(null, new IntegrationOptions { SecretKey = Base64("unit-test-key-of-thirty-two-byte") })
                .Succeeded,
            Is.True);

    [TestCase(Webhook, "…qRsT")]
    [TestCase("abc", "…")]
    [TestCase("   ", null)]
    [TestCase(null, null)]
    public void Should_KeepOnlyTheTail_When_ASecretIsHinted(string? secret, string? hint) =>
        Assert.That(SecretHint.Of(secret), Is.EqualTo(hint));

    [Test]
    public void Should_RemoveTheSecret_When_ATransportQuotedIt()
    {
        var redacted = SecretRedaction.Apply($"Bad token api-token-value at {Webhook}", " api-token-value ");

        Assert.That(redacted, Is.EqualTo("Bad token [redacted] at https://hooks.slack.com/[redacted]"));
    }

    [Test]
    public void Should_DropThePath_When_AUrlNobodyPassedInAppears() =>
        Assert.That(
            SecretRedaction.Apply("302 to https://hooks.slack.com/services/T1/B2/SeCrEtPaRt", null),
            Is.EqualTo("302 to https://hooks.slack.com/[redacted]"));

    [Test]
    public void Should_LeaveTheMessage_When_ItHoldsNoUrlAndNoSecret() =>
        Assert.That(SecretRedaction.Apply("Connection timed out", Webhook), Is.EqualTo("Connection timed out"));
}
