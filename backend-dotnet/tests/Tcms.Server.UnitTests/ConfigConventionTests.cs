using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Auth;

namespace Tcms.Server.UnitTests;

/// <summary>
/// Plan 026 D4: every secret is a required setting with no default — none in any committed <c>appsettings*.json</c>, and
/// the host refuses to start without one. Ports the intent of <c>backend/src/test/java/com/tcms/config/ConfigConventionTest.java</c>,
/// whose subject (Spring's <c>${VAR:-x}</c> placeholder text) has no .NET counterpart: here the default would be a value
/// committed beside the key.
/// </summary>
[TestFixture]
public sealed class ConfigConventionTests
{
    private const string GeneratedSecret = "3q2+7wABAgMEBQYHCAkKCwwNDg8QERITFBUWFxgZGhscHR4fICEiIyQlJicoKSo";

    [Test]
    public void Should_CommitNoSecretValue_When_AnyAppSettingsFileIsRead()
    {
        var root = CommittedSettings.Root();

        var committed = CommittedSettings.Files(root)
            .SelectMany(file => CommittedSettings.SecretsIn(File.ReadAllText(file.FullName)).Select(key => $"{file.Name}: {key}"));

        Assert.That(committed, Is.Empty, $"a secret with a value under {root.FullName}; supply it from the environment instead");
    }

    [TestCase("""{ "Tcms": { "Auth": { "Jwt": { "Secret": "committed" } } } }""", "Tcms:Auth:Jwt:Secret")]
    [TestCase("""{ "Tcms": { "Auth": { "ProviderSecretKey": "committed" } } }""", "Tcms:Auth:ProviderSecretKey")]
    [TestCase("""{ "Smtp": { "Password": "committed" } }""", "Smtp:Password")]
    [TestCase("""{ "Things": [ { "ApiKey": "committed" } ] }""", "Things:0:ApiKey")]
    [TestCase("""{ "OTEL_EXPORTER_OTLP_HEADERS": "authorization=committed" }""", "OTEL_EXPORTER_OTLP_HEADERS")]
    [TestCase("""{ "OTEL_EXPORTER_OTLP_TRACES_HEADERS": "authorization=committed" }""", "OTEL_EXPORTER_OTLP_TRACES_HEADERS")]
    public void Should_FindTheSecret_When_ItIsCommittedWithAValue(string json, string key)
    {
        Assert.That(CommittedSettings.SecretsIn(json), Is.EqualTo(new[] { key }));
    }

    [TestCase("""{ "Tcms": { "Auth": { "Jwt": { "Secret": "" } } } }""")]
    [TestCase("""{ "Tcms": { "Auth": { "Jwt": { "Secret": null } } } }""")]
    [TestCase("""{ "Logging": { "LogLevel": { "Default": "Information" } }, "KeyRing": "x" }""")]
    [TestCase("""{ "OTEL_EXPORTER_OTLP_HEADERS": "", "OTEL_EXPORTER_OTLP_ENDPOINT": "http://collector:4317" }""")]
    public void Should_FindNothing_When_TheKeyIsEmptyOrNotASecret(string json)
    {
        Assert.That(CommittedSettings.SecretsIn(json), Is.Empty);
    }

    [Test]
    public async Task Should_RefuseToStart_When_NoJwtSecretIsConfigured()
    {
        await using var app = await TcmsApp.BuildAsync([], CancellationToken.None);

        Assert.That(
            () => app.Services.GetRequiredService<IOptions<JwtOptions>>().Value,
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("is required and has no default"));
    }

    [Test]
    public async Task Should_RefuseToStart_When_TheJwtSecretIsAShellDefaultsResidue()
    {
        await using var app = await TcmsApp.BuildAsync(
            ["--Tcms:Auth:Jwt:Secret=?a JWT signing secret of at least 32 characters is required"], CancellationToken.None);

        Assert.That(
            () => app.Services.GetRequiredService<IOptions<JwtOptions>>().Value,
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("`?` or `-`"));
    }

    [Test]
    public async Task Should_Start_When_AGeneratedJwtSecretIsConfigured()
    {
        await using var app = await TcmsApp.BuildAsync([$"--Tcms:Auth:Jwt:Secret={GeneratedSecret}"], CancellationToken.None);

        Assert.That(app.Services.GetRequiredService<IOptions<JwtOptions>>().Value.Secret, Is.EqualTo(GeneratedSecret));
    }
}
