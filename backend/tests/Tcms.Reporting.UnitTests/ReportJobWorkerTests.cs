using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Tcms.Reporting.UnitTests;

/// <summary>
/// <see cref="ReportJobWorker"/> on a <see cref="FakeTimeProvider"/>, over a recording pass: the Java scheduler's one minute and
/// thirty seconds (plan 031 D5), and what one company's turn calls.
/// </summary>
[TestFixture]
public sealed class ReportJobWorkerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    [Test]
    public async Task Should_RunPastOneMinuteAndThenEveryThirtySeconds_When_TheClockAdvances()
    {
        var (worker, pass, time) = Build();
        await worker.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromSeconds(59));
        var early = pass.Runs;
        time.Advance(TimeSpan.FromSeconds(1));
        await pass.WaitForAsync(1);
        time.Advance(TimeSpan.FromSeconds(29));
        var beforeTheInterval = pass.Runs;
        time.Advance(TimeSpan.FromSeconds(1));
        await pass.WaitForAsync(2);
        await worker.StopAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(early, Is.Zero, "fifty-nine seconds are not a minute");
            Assert.That(beforeTheInterval, Is.EqualTo(1), "twenty-nine seconds are not thirty");
            Assert.That(pass.Runs, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_KeepLooping_When_APassFails()
    {
        var (worker, pass, time) = Build();
        pass.FailNext = new InvalidOperationException("the company list is unreadable");
        await worker.StartAsync(CancellationToken.None);

        time.Advance(ReportJobWorker.InitialDelay);
        await pass.WaitForAsync(1);
        time.Advance(ReportJobWorker.Interval);
        await pass.WaitForAsync(2);
        await worker.StopAsync(CancellationToken.None);
        await worker.ExecuteTask!.WaitAsync(Patience);

        Assert.That(worker.ExecuteTask.IsCompletedSuccessfully, Is.True);
    }

    [Test]
    public async Task Should_RethrowShutdown_When_ThePassIsCancelled()
    {
        var (worker, pass, _) = Build();
        pass.FailNext = new OperationCanceledException();
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();

        Assert.That(() => worker.RunGuardedAsync(stopping.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void Should_DisposeCleanly_When_NeverStarted()
    {
        var (worker, _, _) = Build();

        Assert.That(worker.Dispose, Throws.Nothing);
    }

    [Test]
    public async Task Should_DrainTheCompanysQueue_When_ItIsItsTurn()
    {
        var runner = Substitute.For<IReportJobRunner>();
        runner.RunPendingJobsAsync(CancellationToken.None).Returns(3);
        await using var company = new ServiceCollection().AddSingleton(runner).BuildServiceProvider();

        var ran = await ReportJobPass.RunCompanyAsync(company, CancellationToken.None);

        Assert.That(ran, Is.EqualTo(3));
    }

    private static (ReportJobWorker Worker, RecordingPass Pass, FakeTimeProvider Time) Build()
    {
        var time = new FakeTimeProvider(Start);
        var pass = new RecordingPass();
        return (new ReportJobWorker(pass, time, NullLogger<ReportJobWorker>.Instance), pass, time);
    }

    private sealed class RecordingPass : IReportJobPass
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
