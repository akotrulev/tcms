using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Tcms.Reporting.UnitTests;

/// <summary>
/// <see cref="ExecutionFactJob"/> on a <see cref="FakeTimeProvider"/>, over a recording pass: the Java scheduler's three and
/// fifteen minutes (plan 031 D5).
/// </summary>
[TestFixture]
public sealed class ExecutionFactJobTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Test]
    public async Task Should_RunPastThreeMinutesAndThenEveryFifteen_When_TheClockAdvances()
    {
        var (job, pass, time) = Build();
        await job.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromMinutes(2));
        var early = pass.Runs;
        time.Advance(TimeSpan.FromMinutes(1));
        await pass.WaitForAsync(1);
        time.Advance(TimeSpan.FromMinutes(14));
        var beforeTheInterval = pass.Runs;
        time.Advance(TimeSpan.FromMinutes(1));
        await pass.WaitForAsync(2);
        await job.StopAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(early, Is.Zero, "two minutes are not three");
            Assert.That(beforeTheInterval, Is.EqualTo(1), "fourteen minutes are not fifteen");
            Assert.That(pass.Runs, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_KeepLooping_When_APassFails()
    {
        var (job, pass, time) = Build();
        pass.FailNext = new InvalidOperationException("the company list is unreadable");
        await job.StartAsync(CancellationToken.None);

        time.Advance(ExecutionFactJob.InitialDelay);
        await pass.WaitForAsync(1);
        time.Advance(ExecutionFactJob.Interval);
        await pass.WaitForAsync(2);
        await job.StopAsync(CancellationToken.None);
        await job.ExecuteTask!.WaitAsync(Patience);

        Assert.That(job.ExecuteTask.IsCompletedSuccessfully, Is.True);
    }

    [Test]
    public async Task Should_RethrowShutdown_When_ThePassIsCancelled()
    {
        var (job, pass, _) = Build();
        pass.FailNext = new OperationCanceledException();
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();

        Assert.That(() => job.RunGuardedAsync(stopping.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public async Task Should_ReleaseItsTimer_When_Disposed()
    {
        var time = new TimerWatch();
        var job = new ExecutionFactJob(new RecordingPass(), time, NullLogger<ExecutionFactJob>.Instance);
        await job.StartAsync(CancellationToken.None);

        job.Dispose();

        Assert.That(time.Disposed, Is.EqualTo(1));
    }

    [Test]
    public void Should_DisposeCleanly_When_NeverStarted()
    {
        var (job, _, _) = Build();

        Assert.That(job.Dispose, Throws.Nothing);
    }

    private static (ExecutionFactJob Job, RecordingPass Pass, FakeTimeProvider Time) Build()
    {
        var time = new FakeTimeProvider(Start);
        var pass = new RecordingPass();
        return (new ExecutionFactJob(pass, time, NullLogger<ExecutionFactJob>.Instance), pass, time);
    }

    /// <summary>A fake clock that counts the timers it handed out and got back.</summary>
    private sealed class TimerWatch : FakeTimeProvider
    {
        public int Disposed { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            new Watched(this, base.CreateTimer(callback, state, dueTime, period));

        private sealed class Watched(TimerWatch owner, ITimer timer) : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => timer.Change(dueTime, period);

            public void Dispose()
            {
                owner.Disposed++;
                timer.Dispose();
            }

            public ValueTask DisposeAsync()
            {
                owner.Disposed++;
                return timer.DisposeAsync();
            }
        }
    }

    private sealed class RecordingPass : IExecutionFactPass
    {
        private readonly SemaphoreSlim ran = new(0);
        private int runs;

        public int Runs => Volatile.Read(ref runs);

        public Exception? FailNext { get; set; }

        public Task RunAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref runs);
            ran.Release();
            var failure = FailNext;
            FailNext = null;
            return failure is null ? Task.CompletedTask : Task.FromException(failure);
        }

        /// <summary>Waits until the pass has started <paramref name="wanted"/> times in all.</summary>
        public async Task WaitForAsync(int wanted)
        {
            while (Runs < wanted)
            {
                Assert.That(await ran.WaitAsync(Patience), Is.True, $"pass {wanted} never started");
            }
        }
    }
}
