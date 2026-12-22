namespace Tcms.Assist.UnitTests;

/// <summary>A save of the server agent's settings, judged without a database.</summary>
[TestFixture]
public sealed class ServerAgentEditTests
{
    private static readonly AssistModelOption[] Models =
    [
        new() { Provider = "anthropic", Id = "claude", Label = "Claude" },
        new() { Provider = "openai", Id = "gpt", Label = "GPT" },
    ];

    private static readonly ServerAgentBody Valid = new("anthropic", "claude", "  sk-12345678  ", false, 1_000);

    [Test]
    public void Should_TrimTheKeyAndKeepTheRest_When_TheSaveIsSound()
    {
        var (edit, errors) = ServerAgentEdit.Validate(Valid, Models, null);

        Assert.Multiple(() =>
        {
            Assert.That(errors, Is.Empty);
            Assert.That(edit, Is.EqualTo(new ServerAgentEdit("anthropic", "claude", "sk-12345678", false, 1_000)));
        });
    }

    [Test]
    public void Should_NeedNoKey_When_TheProviderIsUnchanged() =>
        Assert.That(ServerAgentEdit.Validate(Valid with { ApiKey = null }, Models, "anthropic").Edit?.ApiKey, Is.Null);

    [TestCase(null)]
    [TestCase("openai")]
    public void Should_AskForTheKey_When_ThereIsNoneForThisProvider(string? stored) =>
        Assert.That(ServerAgentEdit.Validate(Valid with { ApiKey = null }, Models, stored).Errors.Keys, Is.EqualTo(new[] { "apiKey" }));

    [TestCase(7, false)]
    [TestCase(8, true)]
    [TestCase(500, true)]
    [TestCase(501, false)]
    public void Should_BoundTheKeysLength(int length, bool accepted) =>
        Assert.That(
            ServerAgentEdit.Validate(Valid with { ApiKey = new string('k', length) }, Models, null).Edit is not null,
            Is.EqualTo(accepted));

    [TestCase(999L, false)]
    [TestCase(1_000_000_000L, true)]
    [TestCase(1_000_000_001L, false)]
    [TestCase(null, false)]
    public void Should_BoundTheMonthlyBudget(long? budget, bool accepted) =>
        Assert.That(
            ServerAgentEdit.Validate(Valid with { MonthlyTokenBudget = budget }, Models, null).Edit is not null,
            Is.EqualTo(accepted));

    [TestCase("mistral", "claude", "provider")]
    [TestCase(null, "claude", "provider")]
    [TestCase("openai", "claude", "model")]
    [TestCase("anthropic", null, "model")]
    public void Should_NameTheField_When_ProviderOrModelIsNotOffered(string? provider, string? model, string field) =>
        Assert.That(
            ServerAgentEdit.Validate(Valid with { Provider = provider, Model = model }, Models, null).Errors.Keys,
            Is.EqualTo(new[] { field }));

    [Test]
    public void Should_RefuseAnUnsaidSwitch() =>
        Assert.That(ServerAgentEdit.Validate(Valid with { Enabled = null }, Models, null).Errors.Keys, Is.EqualTo(new[] { "enabled" }));
}
