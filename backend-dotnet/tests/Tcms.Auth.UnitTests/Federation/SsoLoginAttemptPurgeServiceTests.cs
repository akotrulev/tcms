using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>The hourly purge outlives a failed run and stops cleanly on shutdown.</summary>
[TestFixture]
public sealed class SsoLoginAttemptPurgeServiceTests
{
    private static SsoLoginAttemptPurgeService ServiceOver(ISsoLoginAttemptPurge purge) =>
        new(purge, TimeProvider.System, NullLogger<SsoLoginAttemptPurgeService>.Instance);

    [Test]
    public async Task Should_RunThePurge_When_ARunIsDue()
    {
        var purge = Substitute.For<ISsoLoginAttemptPurge>();
        purge.PurgeExpiredAsync(Arg.Any<CancellationToken>()).Returns(3);
        using var service = ServiceOver(purge);

        await service.RunGuardedAsync(CancellationToken.None);

        await purge.Received(1).PurgeExpiredAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public void Should_SurviveTheRun_When_ThePurgeFails()
    {
        var purge = Substitute.For<ISsoLoginAttemptPurge>();
        purge.PurgeExpiredAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("database down"));
        using var service = ServiceOver(purge);

        Assert.DoesNotThrowAsync(() => service.RunGuardedAsync(CancellationToken.None));
    }

    [Test]
    public void Should_StopWithTheHost_When_ShutdownCancelsTheRun()
    {
        using var stopping = new CancellationTokenSource();
        stopping.Cancel();
        var purge = Substitute.For<ISsoLoginAttemptPurge>();
        purge.PurgeExpiredAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException(stopping.Token));
        using var service = ServiceOver(purge);

        Assert.ThrowsAsync<OperationCanceledException>(() => service.RunGuardedAsync(stopping.Token));
    }

    [Test]
    public async Task Should_EndQuietly_When_TheHostStopsBeforeTheFirstRun()
    {
        var purge = Substitute.For<ISsoLoginAttemptPurge>();
        using var service = ServiceOver(purge);
        using var stopping = new CancellationTokenSource();

        await service.StartAsync(stopping.Token);
        await service.StopAsync(CancellationToken.None);

        await purge.DidNotReceiveWithAnyArgs().PurgeExpiredAsync(default);
    }
}
