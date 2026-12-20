using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Tcms.Storage;
using Tcms.Tracker.Attachments;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;

namespace Tcms.Tracker.UnitTests.Attachments;

/// <summary>
/// TP-061: what counts as an expired draft, and when the sweep runs, on a <see cref="FakeTimeProvider"/>. That it reaches
/// every company and takes rows and bytes is <c>Tcms.IntegrationTests</c>' <c>DraftSweepTests</c>.
/// </summary>
[TestFixture]
public sealed class DraftSweeperTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    [TestCase(24 * 60 + 1, true)]
    [TestCase(24 * 60, false)]
    [TestCase(24 * 60 - 1, false)]
    public void Should_ExpireADraftOnlyPastItsDay_When_ItsAgeIsJudged(int ageInMinutes, bool expired)
    {
        var draft = Draft(Now - TimeSpan.FromMinutes(ageInMinutes));

        Assert.That(DraftSweeper.Expired(Now).Compile()(draft), Is.EqualTo(expired));
    }

    [Test]
    public void Should_KeepAFile_When_ItIsNoDraft()
    {
        var onACase = AttachmentRow.ForCase(
            default, default, default, default, "key", Upload(), new BlobFacts(3, "sum"), default, Now.AddDays(-3));

        Assert.That(DraftSweeper.Expired(Now).Compile()(onACase), Is.False);
    }

    [TestCase("2026-12-20T09:00:00Z", "00:07:00")]
    [TestCase("2026-12-20T09:06:59Z", "00:00:01")]
    [TestCase("2026-12-20T09:06:59.500Z", "01:00:00.500")]
    [TestCase("2026-12-20T09:07:00Z", "01:00:00")]
    [TestCase("2026-12-20T09:30:00Z", "00:37:00")]
    [TestCase("2026-12-20T23:59:00Z", "00:08:00")]
    [TestCase("2026-12-20T11:00:00+02:00", "00:07:00")]
    public void Should_WaitForTheNextSeventhMinute_When_TheClockReads(string now, string wait) =>
        Assert.That(
            DraftSweeper.UntilNextRun(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture)),
            Is.EqualTo(TimeSpan.Parse(wait, System.Globalization.CultureInfo.InvariantCulture)));

    [Test]
    public async Task Should_RunAtTheSeventhMinuteOfEveryHour_When_TheClockAdvances()
    {
        var (sweeper, pass, time) = Build();
        await sweeper.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromMinutes(7) - TimeSpan.FromSeconds(1));
        var early = pass.Runs;
        time.Advance(TimeSpan.FromSeconds(1));
        await pass.WaitForAsync(1);
        time.Advance(TimeSpan.FromHours(1) - TimeSpan.FromSeconds(1));
        var beforeTheHour = pass.Runs;
        time.Advance(TimeSpan.FromSeconds(1));
        await pass.WaitForAsync(2);
        await sweeper.StopAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(early, Is.Zero);
            Assert.That(beforeTheHour, Is.EqualTo(1));
            Assert.That(pass.Runs, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_KeepLooping_When_APassFails()
    {
        var (sweeper, pass, time) = Build();
        pass.FailNext = new InvalidOperationException("the company list is unreadable");
        await sweeper.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromMinutes(7));
        await pass.WaitForAsync(1);
        time.Advance(TimeSpan.FromHours(1));
        await pass.WaitForAsync(2);
        await sweeper.StopAsync(CancellationToken.None);
        await sweeper.ExecuteTask!.WaitAsync(Patience);

        Assert.That(sweeper.ExecuteTask.IsCompletedSuccessfully, Is.True);
    }

    [Test]
    public async Task Should_RethrowShutdown_When_ThePassIsCancelled()
    {
        var (sweeper, pass, _) = Build();
        pass.FailNext = new OperationCanceledException();
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();

        Assert.That(() => sweeper.RunGuardedAsync(stopping.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    private static BlobUpload Upload() => new("shot.png", "image/png", 3, Stream.Null);

    private static AttachmentRow Draft(DateTimeOffset uploadedAt) =>
        AttachmentRow.ForDraft(default, default, default, "key", Upload(), new BlobFacts(3, "sum"), default, uploadedAt);

    private static (DraftSweeper Sweeper, RecordingPass Pass, FakeTimeProvider Time) Build()
    {
        var time = new FakeTimeProvider(Now);
        var pass = new RecordingPass();
        return (new DraftSweeper(pass, time, NullLogger<DraftSweeper>.Instance), pass, time);
    }

    private sealed class RecordingPass : IDraftSweepPass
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
                Assert.That(await ran.WaitAsync(Patience), Is.True, $"run {wanted} never started");
            }
        }
    }
}
