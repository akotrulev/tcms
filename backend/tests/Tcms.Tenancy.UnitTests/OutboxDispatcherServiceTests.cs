using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class OutboxDispatcherServiceTests
{
    [Test]
    public async Task Should_NotRunTheLoop_When_TheOutboxIsDisabled()
    {
        await using var provider = TenancyServices.Build(customize: services =>
            services.Configure<OutboxOptions>(options => options.Enabled = false));
        var service = provider.GetServices<IHostedService>().OfType<OutboxDispatcherService>().Single();

        await service.StartAsync(CancellationToken.None);
        var loop = service.ExecuteTask ?? throw new InvalidOperationException("StartAsync did not start ExecuteAsync.");

        Assert.That(() => loop.WaitAsync(TimeSpan.FromSeconds(10)), Throws.Nothing, "disabled ends at once rather than waiting on the fake clock, which never moves");
    }

    [Test]
    public async Task Should_WaitForTheInitialDelay_When_Started()
    {
        var time = new TimerSignal(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));
        await using var provider = TenancyServices.Build(time: time);
        var service = provider.GetServices<IHostedService>().OfType<OutboxDispatcherService>().Single();

        await service.StartAsync(CancellationToken.None);
        Assert.That(await time.WaitForTimerAsync(), Is.True, "the loop never started");
        var waiting = service.ExecuteTask?.IsCompleted;
        await service.StopAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(waiting, Is.False, "off the start-up path until the fake clock passes a minute");
            Assert.That(service.ExecuteTask?.IsCompletedSuccessfully, Is.True, "stopping is not a failure");
        });
    }

    [Test]
    public async Task Should_SurviveTheRun_When_TheDatabaseIsUnreachable()
    {
        await using var provider = TenancyServices.Build(connectionString: TenancyServices.Refused);
        var service = provider.GetServices<IHostedService>().OfType<OutboxDispatcherService>().Single();

        Assert.That(() => service.RunGuardedAsync(CancellationToken.None), Throws.Nothing, "a database down for a minute must not end delivery until a restart");
    }

    [Test]
    public async Task Should_StopQuietly_When_ShutdownInterruptsARun()
    {
        await using var provider = TenancyServices.Build(connectionString: TenancyServices.Refused);
        var service = provider.GetServices<IHostedService>().OfType<OutboxDispatcherService>().Single();
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();

        Assert.That(() => service.RunGuardedAsync(stopping.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    /// <summary>
    /// Says when the loop has started to wait. .NET 10 queues <c>ExecuteAsync</c> under the stopping token, so a stop that arrives first
    /// cancels a loop that never ran.
    /// </summary>
    private sealed class TimerSignal(DateTimeOffset start) : FakeTimeProvider(start)
    {
        private readonly SemaphoreSlim created = new(0);

        public Task<bool> WaitForTimerAsync() => created.WaitAsync(TimeSpan.FromSeconds(10));

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            created.Release();
            return timer;
        }
    }
}
