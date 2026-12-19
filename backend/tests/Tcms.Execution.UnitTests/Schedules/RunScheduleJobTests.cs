using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Tcms.Execution.Schedules;

namespace Tcms.Execution.UnitTests.Schedules;

/// <summary><see cref="RunScheduleJob"/> on a <see cref="FakeTimeProvider"/>, over a recording pass.</summary>
[TestFixture]
public sealed class RunScheduleJobTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Test]
    public async Task Should_RunPastThreeMinutesAndThenEveryMinute_When_TheClockAdvances()
    {
        var (job, pass, time) = Build(enabled: true);
        await job.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromMinutes(2));
        var early = pass.Runs;
        time.Advance(TimeSpan.FromMinutes(1));
        await pass.WaitForAsync(1);
        time.Advance(TimeSpan.FromSeconds(59));
        var beforeTheMinute = pass.Runs;
        time.Advance(TimeSpan.FromSeconds(1));
        await pass.WaitForAsync(2);
        await job.StopAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(early, Is.Zero, "two minutes are not three");
            Assert.That(beforeTheMinute, Is.EqualTo(1), "59 seconds are not a minute");
            Assert.That(pass.Runs, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_NeverRun_When_Disabled()
    {
        var (job, pass, time) = Build(enabled: false);
        await job.StartAsync(CancellationToken.None);

        await job.ExecuteTask!.WaitAsync(Patience);
        time.Advance(TimeSpan.FromHours(1));

        Assert.That(pass.Runs, Is.Zero);
    }

    [Test]
    public async Task Should_KeepLooping_When_APassFails()
    {
        var (job, pass, time) = Build(enabled: true);
        pass.FailNext = new InvalidOperationException("the company list is unreadable");
        await job.StartAsync(CancellationToken.None);

        time.Advance(RunScheduleJob.InitialDelay);
        await pass.WaitForAsync(1);
        time.Advance(RunScheduleJob.Interval);
        await pass.WaitForAsync(2);
        await job.StopAsync(CancellationToken.None);
        await job.ExecuteTask!.WaitAsync(Patience);

        Assert.That(job.ExecuteTask.IsCompletedSuccessfully, Is.True);
    }

    [Test]
    public async Task Should_RethrowShutdown_When_ThePassIsCancelled()
    {
        var (job, pass, _) = Build(enabled: true);
        pass.FailNext = new OperationCanceledException();
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();

        Assert.That(() => job.RunGuardedAsync(stopping.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    private static (RunScheduleJob Job, RecordingPass Pass, FakeTimeProvider Time) Build(bool enabled)
    {
        var time = new FakeTimeProvider(Start);
        var pass = new RecordingPass();
        var options = Options.Create(new RunScheduleOptions { Enabled = enabled });
        return (new RunScheduleJob(pass, options, time, NullLogger<RunScheduleJob>.Instance), pass, time);
    }

    private sealed class RecordingPass : IRunSchedulePass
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
