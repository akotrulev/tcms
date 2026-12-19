using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Tcms.Tracker.Imports;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary><see cref="ImportReaperJob"/> on a <see cref="FakeTimeProvider"/>, over a recording pass.</summary>
[TestFixture]
public sealed class ImportReaperJobTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Test]
    public async Task Should_RunAfterTwoMinutesAndThenEveryFive_When_TheClockAdvances()
    {
        var (job, pass, time) = Build();
        await job.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromSeconds(119));
        var early = pass.Runs;
        time.Advance(TimeSpan.FromSeconds(1));
        await pass.WaitForAsync(1);
        time.Advance(TimeSpan.FromSeconds(299));
        var beforeTheInterval = pass.Runs;
        time.Advance(TimeSpan.FromSeconds(1));
        await pass.WaitForAsync(2);
        await job.StopAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(early, Is.Zero);
            Assert.That(beforeTheInterval, Is.EqualTo(1));
            Assert.That(pass.Runs, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_KeepLooping_When_APassFails()
    {
        var (job, pass, time) = Build();
        pass.FailNext = new InvalidOperationException("the company list is unreadable");
        await job.StartAsync(CancellationToken.None);

        time.Advance(ImportReaperJob.InitialDelay);
        await pass.WaitForAsync(1);
        time.Advance(ImportReaperJob.Interval);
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

    private static (ImportReaperJob Job, RecordingPass Pass, FakeTimeProvider Time) Build()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 19, 9, 0, 0, TimeSpan.Zero));
        var pass = new RecordingPass();
        return (new ImportReaperJob(pass, time, NullLogger<ImportReaperJob>.Instance), pass, time);
    }

    private sealed class RecordingPass : IImportReapPass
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
