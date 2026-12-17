using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Provisioning.UnitTests;

/// <summary>
/// Every verb has its command — the Java <c>OperatorCommandsTest.everyVerb</c> and <c>ExportCompanyCommandTest.theVerbIsRegistered</c>.
/// Which arguments name a verb at all is the host's question: <c>Tcms.Server.UnitTests.OperatorVerbsTests</c>.
/// </summary>
[TestFixture]
public sealed class OperatorCommandsTests
{
    [Test]
    public async Task Should_FindOneCommandPerVerb_When_TheModuleIsRegistered()
    {
        await using var provider = ProvisioningServices.Build();

        var commands = provider.GetServices<IOperatorCommand>().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(OperatorCommands.All, Is.Not.Empty, "precondition: there are verbs, or this asserts nothing");
            Assert.That(commands.Select(command => command.Name), Is.EquivalentTo(OperatorCommands.All),
                "a verb without a command would be accepted and then fail");
            Assert.That(commands.Select(command => command.SpanName), Is.Unique);
        });
    }

    [Test]
    public async Task Should_NameItsOwnVerbInItsUsage_When_ACommandIsMisused()
    {
        await using var provider = ProvisioningServices.Build();

        var foreign = provider.GetServices<IOperatorCommand>()
            .Where(command => !command.Usage.StartsWith($"Usage:\n  {command.Name} --", StringComparison.Ordinal))
            .Select(command => command.Name);

        Assert.That(foreign, Is.Empty);
    }
}
