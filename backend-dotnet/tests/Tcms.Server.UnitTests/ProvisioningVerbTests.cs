using Tcms.Provisioning;

namespace Tcms.Server.UnitTests;

/// <summary>
/// The composition every provisioning verb shares, with no web host and no session signing key. What the verbs do is the
/// integration suite's; the unreachable case points at a closed local port, which refuses at once.
/// </summary>
[TestFixture]
public sealed class ProvisioningVerbTests
{
    private const string Refused = "Host=127.0.0.1;Port=1;Database=tcms;Username=tcms_owner;Timeout=2";

    [Test]
    public async Task Should_ExitTwoNamingTheSetting_When_TheOwnerConnectionIsMissing()
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();

        var exitCode = await new ProvisioningVerb(OperatorCommands.GrantInstanceAdmin, output, error)
            .RunAsync(["--email=ops@acme.test", "--ConnectionStrings:Owner="], CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(2));
            Assert.That(error.ToString(), Does.Contain("ConnectionStrings:Owner is required"));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    [Test]
    public async Task Should_ExitOneWithEveryVerb_When_TheDatabaseRefusesTheConnection(
        [ValueSource(typeof(OperatorCommands), nameof(OperatorCommands.All))] string verb)
    {
        await using var output = new StringWriter();

        var exitCode = await new ProvisioningVerb(verb, output, TextWriter.Null).RunAsync(
            [
                "--slug=acme", "--name=Acme", "--admin-email=ops@acme.test", "--admin-name=Ops", "--email=ops@acme.test",
                "--out=never-written.zip", "--environment=Development", $"--ConnectionStrings:Owner={Refused}",
            ],
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(output.ToString(), Does.StartWith($"{verb} failed and nothing was changed."));
        });
    }
}
