namespace Tcms.Server.UnitTests;

/// <summary>
/// The verb's refusals. Its success path needs a database and is the integration suite's (Q1); the
/// unreachable case points at a closed local port, which refuses at once.
/// </summary>
[TestFixture]
public sealed class MigrateVerbTests
{
    private const string Refused = "Host=127.0.0.1;Port=1;Database=tcms;Username=tcms_owner;Timeout=2";

    [Test]
    public async Task Should_ExitTwoNamingTheSetting_When_TheOwnerConnectionIsMissing()
    {
        await using var error = new StringWriter();

        var exitCode = await new MigrateVerb(error).RunAsync(["--ConnectionStrings:Owner="], CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(MigrateVerb.ConfigurationExitCode));
            Assert.That(error.ToString(), Does.Contain("ConnectionStrings:Owner is required"));
        });
    }

    [Test]
    public async Task Should_ExitOne_When_TheDatabaseRefusesTheConnection()
    {
        await using var error = new StringWriter();

        var exitCode = await new MigrateVerb(error).RunAsync([$"--ConnectionStrings:Owner={Refused}"], CancellationToken.None);

        Assert.That(exitCode, Is.EqualTo(MigrateVerb.FailedExitCode));
    }

    [Test]
    public void Should_FindTheCopiedScripts_When_Built()
    {
        Assert.That(Directory.GetFiles(MigrateVerb.ScriptsDirectory, "V*.sql"), Has.Length.EqualTo(35));
    }
}
