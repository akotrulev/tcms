using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Assist.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Assist.UnitTests;

/// <summary>The <b>Daily digest</b> switch of a server agent and the queue it feeds, as plan 049 B1 declares them.</summary>
[TestFixture]
public sealed class DailyDigestTests
{
    [Test]
    public void Should_SwitchTheDailyDigestOn_When_AServerAgentIsSetUp()
    {
        var agent = ServerAgent.SetUp(
            Guid.Empty, Guid.Empty, Guid.Empty, "anthropic", "model", new SealedKey([1], "1234"), enabled: true, budget: 1,
            userId: Guid.Empty, now: DateTimeOffset.UnixEpoch);

        Assert.That(agent.DailyDigest, Is.True);
    }

    [Test]
    public async Task Should_AlwaysSendTheSwitch_When_AServerAgentIsInserted()
    {
        await using var provider = AssistServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var generated = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model
            .FindEntityType(typeof(ServerAgent))?.FindProperty(nameof(ServerAgent.DailyDigest))?.ValueGenerated;

        Assert.That(generated, Is.EqualTo(ValueGenerated.Never));
    }

    [Test]
    public async Task Should_ResolveTheDailyQueueFromTheRoot_When_AssistIsRegistered()
    {
        await using var provider = AssistServices.Build();

        var queue = provider.GetService<IDigestQueue>();

        Assert.That(queue, Is.Not.Null);
    }
}
