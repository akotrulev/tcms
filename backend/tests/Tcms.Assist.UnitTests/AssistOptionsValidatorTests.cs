using Microsoft.Extensions.Options;

namespace Tcms.Assist.UnitTests;

[TestFixture]
public sealed class AssistOptionsValidatorTests
{
    private static readonly string Secret = new('s', 32);
    private static readonly string Key = Convert.ToBase64String(new byte[32]);

    private static AssistOptions Valid() => new()
    {
        Enabled = true,
        GatewaySecret = Secret,
        SecretKey = Key,
        Models = [new AssistModelOption { Provider = "anthropic", Id = "claude-sonnet-5-5", Label = "Sonnet" }],
    };

    private static ValidateOptionsResult Check(AssistOptions options) => new AssistOptionsValidator().Validate(null, options);

    [Test]
    public void Should_Pass_When_AiIsOffAndNothingElseIsSet() =>
        Assert.That(Check(new AssistOptions()).Succeeded, Is.True);

    [Test]
    public void Should_Pass_When_EnabledWithBothSecretsAndAModel() =>
        Assert.That(Check(Valid()).Succeeded, Is.True);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_NameTheKey_When_TheGatewaySecretIsMissing(string? secret)
    {
        var options = Valid();
        options.GatewaySecret = secret;

        var result = Check(options);

        Assert.That(result.Failures, Has.One.Contains("Tcms:Assist:GatewaySecret is required"));
    }

    [Test]
    public void Should_Refuse_When_TheGatewaySecretIsOneCharacterShort()
    {
        var options = Valid();
        options.GatewaySecret = new string('s', 31);

        Assert.That(Check(options).Failures, Has.One.Contains("at least 32 characters"));
    }

    [TestCase("?" + "ssssssssssssssssssssssssssssssss")]
    [TestCase("-" + "ssssssssssssssssssssssssssssssss")]
    public void Should_Refuse_When_TheGatewaySecretIsAShellPlaceholdersResidue(string secret)
    {
        var options = Valid();
        options.GatewaySecret = secret;

        Assert.That(Check(options).Failures, Has.One.Contains("placeholder"));
    }

    [Test]
    public void Should_NameTheKey_When_TheSecretKeyIsMissing()
    {
        var options = Valid();
        options.SecretKey = null;

        Assert.That(Check(options).Failures, Has.One.Contains("Tcms:Assist:SecretKey is required"));
    }

    [TestCase("not base64!")]
    [TestCase("AAAA")]
    public void Should_Refuse_When_TheSecretKeyIsNotThirtyTwoBytesOfBase64(string key)
    {
        var options = Valid();
        options.SecretKey = key;

        Assert.That(Check(options).Failures, Has.One.Contains("base64 of exactly 32 bytes"));
    }

    [Test]
    public void Should_Refuse_When_TheSecretKeyIsThirtyThreeBytes()
    {
        var options = Valid();
        options.SecretKey = Convert.ToBase64String(new byte[33]);

        Assert.That(Check(options).Failures, Has.One.Contains("base64 of exactly 32 bytes"));
    }

    [Test]
    public void Should_Refuse_When_NoModelIsListed()
    {
        var options = Valid();
        options.Models = [];

        Assert.That(Check(options).Failures, Has.One.Contains("at least one model"));
    }

    [Test]
    public void Should_Refuse_When_AModelNamesAnUnknownProvider()
    {
        var options = Valid();
        options.Models[0].Provider = "mistral";

        Assert.That(Check(options).Failures, Has.One.Contains("Tcms:Assist:Models:0:Provider"));
    }

    [Test]
    public void Should_Refuse_When_AModelHasNoLabel()
    {
        var options = Valid();
        options.Models[0].Label = " ";

        Assert.That(Check(options).Failures, Has.One.Contains("needs both an Id and a Label"));
    }

    [Test]
    public void Should_Refuse_When_AProviderAndIdRepeat()
    {
        var options = Valid();
        options.Models.Add(new AssistModelOption { Provider = "anthropic", Id = "claude-sonnet-5-5", Label = "Again" });

        Assert.That(Check(options).Failures, Has.One.Contains("Tcms:Assist:Models:1 repeats"));
    }

    [Test]
    public void Should_ReportEveryFailureAtOnce_When_SeveralSettingsAreWrong()
    {
        var result = Check(new AssistOptions { Enabled = true });

        Assert.That(result.Failures, Has.Exactly(3).Items);
    }
}
