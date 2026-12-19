using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Tcms.Repository.Health;

namespace Tcms.Repository.UnitTests.Health;

/// <summary>
/// <see cref="CaseHealthJob"/> on a <see cref="FakeTimeProvider"/>: two minutes after start, then every hour, never on the wall clock. The pass is a recording
/// double (the company loop and its per-company catch are <c>CompanyJobScope</c>'s, tested in <c>Tcms.Tenancy</c>), so what is under test is the timing, and
/// that one failed pass does not end the loop.
/// </summary>
[TestFixture]
public sealed class CaseHealthJobTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Should_WaitTwoMinutes_When_Started()
    {
        var (job, pass, _) = Build();

        await job.StartAsync(CancellationToken.None);
        var before = pass.Runs;
        await job.StopAsync(CancellationToken.None);

        Assert.That(before, Is.Zero, "off the start-up path until the fake clock passes two minutes");
    }

    [Test]
    public async Task Should_RunOncePastTwoMinutesAndThenHourly_When_TheClockAdvances()
    {
        var (job, pass, time) = Build();
        await job.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromMinutes(1));
        var early = pass.Runs;
        time.Advance(TimeSpan.FromMinutes(1));
        await pass.WaitForAsync(1);
        time.Advance(TimeSpan.FromMinutes(59));
        var beforeTheHour = pass.Runs;
        time.Advance(TimeSpan.FromMinutes(1));
        await pass.WaitForAsync(2);
        await job.StopAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(early, Is.Zero, "a minute is not two");
            Assert.That(beforeTheHour, Is.EqualTo(1), "the second pass is an hour after the first tick, not after start");
            Assert.That(pass.Runs, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_KeepLooping_When_APassFails()
    {
        var (job, pass, time) = Build();
        pass.FailNext = new InvalidOperationException("the company list is unreadable");
        await job.StartAsync(CancellationToken.None);

        time.Advance(CaseHealthJob.InitialDelay);
        await pass.WaitForAsync(1);
        time.Advance(CaseHealthJob.Interval);
        await pass.WaitForAsync(2);
        await job.StopAsync(CancellationToken.None);

        Assert.That(job.ExecuteTask?.IsCompletedSuccessfully, Is.True, "one failed pass costs one interval, never the loop");
    }

    [Test]
    public async Task Should_EndQuietly_When_StoppedBetweenPasses()
    {
        var (job, pass, time) = Build();
        await job.StartAsync(CancellationToken.None);
        time.Advance(CaseHealthJob.InitialDelay);
        await pass.WaitForAsync(1);

        await job.StopAsync(CancellationToken.None);

        Assert.That(() => job.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10)), Throws.Nothing);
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
    public void Should_Swallow_When_APassFailsWithoutShutdown()
    {
        var (job, pass, _) = Build();
        pass.FailNext = new InvalidOperationException("boom");

        Assert.That(() => job.RunGuardedAsync(CancellationToken.None), Throws.Nothing);
    }

    private static (CaseHealthJob Job, RecordingPass Pass, FakeTimeProvider Time) Build()
    {
        var time = new FakeTimeProvider(Start);
        var pass = new RecordingPass();
        return (new CaseHealthJob(pass, time, NullLogger<CaseHealthJob>.Instance), pass, time);
    }

    private sealed class RecordingPass : ICaseHealthPass
    {
        private readonly object gate = new();
        private readonly List<(int Wanted, TaskCompletionSource Reached)> waiters = [];
        private int runs;

        public int Runs
        {
            get
            {
                lock (gate)
                {
                    return runs;
                }
            }
        }

        public Exception? FailNext { get; set; }

        public Task RunAsync(CancellationToken cancellationToken)
        {
            lock (gate)
            {
                runs++;
                foreach (var (wanted, reached) in waiters.Where(waiter => waiter.Wanted <= runs))
                {
                    reached.TrySetResult();
                }
            }

            if (FailNext is { } failure)
            {
                FailNext = null;
                throw failure;
            }

            return Task.CompletedTask;
        }

        public Task WaitForAsync(int wanted)
        {
            TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (gate)
            {
                if (runs >= wanted)
                {
                    return Task.CompletedTask;
                }

                waiters.Add((wanted, reached));
            }

            return reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }
}
