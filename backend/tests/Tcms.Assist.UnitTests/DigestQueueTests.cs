using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Tcms.Tenancy.Jobs;

namespace Tcms.Assist.UnitTests;

/// <summary>
/// The daily digest queue (plan 049): which project qualifies, that nothing is queued with AI off, and when the scheduled
/// job calls the pass. What the pass reads and stores needs the database and is the acceptance tests'.
/// </summary>
[TestFixture]
public sealed class DigestQueueTests
{
    private static readonly DateTimeOffset LastHour = new(2026, 12, 17, 4, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private static DigestCandidate Runnable => new(
        Guid.Parse("0193f000-0000-7000-8000-000000049001"), "ALP",
        Archived: false, DailyDigest: true, Enabled: true, KeyRefused: false, MonthlyTokenBudget: 1_000,
        TokensThisMonth: 999, ChangedSinceYesterday: true, DigestOpen: false, NewestDigestAt: null);

    [Test]
    public void Should_Queue_When_TheAgentCanRunAndTheProjectChanged() =>
        Assert.That(Runnable.Qualifies(LastHour), Is.True);

    [TestCaseSource(nameof(Disqualifiers))]
    public void Should_QueueNone_When_OneConditionFails(string condition) =>
        Assert.That(Without(condition).Qualifies(LastHour), Is.False);

    [TestCase("2026-12-17T03:59:59Z", true)]
    [TestCase("2026-12-17T04:00:00Z", false)]
    [TestCase("2026-12-17T04:00:01Z", false)]
    public void Should_QueueOnlyOnceSinceTheDigestHour_When_AnEarlierJobHasEnded(string newest, bool queues)
    {
        var candidate = Runnable with
        {
            NewestDigestAt = DateTimeOffset.Parse(newest, CultureInfo.InvariantCulture).UtcDateTime,
        };

        Assert.That(candidate.Qualifies(LastHour), Is.EqualTo(queues));
    }

    [Test]
    public async Task Should_VisitNoCompanyAndQueueNothing_When_AiIsOff()
    {
        await using var provider = AssistServices.Build();
        var queue = provider.GetRequiredService<IDigestQueue>();

        var queued = await queue.RunAsync(CancellationToken.None);

        Assert.That(queued, Is.Zero);
    }

    [Test]
    public async Task Should_RunThePassAtTheDigestHourAndAgainTheNextDay_When_TheHourComes()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));
        using var passes = new SemaphoreSlim(0);
        var ran = new List<DateTimeOffset>();
        var queue = Substitute.For<IDigestQueue>();
        queue.RunAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            ran.Add(time.GetUtcNow());
            passes.Release();
            return 0;
        });
        using var job = Job(queue, time);
        await job.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromHours(19));
        var first = await passes.WaitAsync(Patience);
        time.Advance(TimeSpan.FromHours(24));
        var second = await passes.WaitAsync(Patience);
        await job.StopAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first && second, Is.True);
            Assert.That(ran, Is.EqualTo(new[] { LastHour, LastHour.AddDays(1) }));
        });
    }

    [Test]
    public async Task Should_KeepRunning_When_APassFails()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 3, 0, 0, TimeSpan.Zero));
        using var passes = new SemaphoreSlim(0);
        var queue = Substitute.For<IDigestQueue>();
        queue.RunAsync(Arg.Any<CancellationToken>()).Returns<int>(_ =>
        {
            passes.Release();
            throw new InvalidOperationException("The database is down.");
        });
        using var job = Job(queue, time);
        await job.StartAsync(CancellationToken.None);

        time.Advance(TimeSpan.FromHours(1));
        var first = await passes.WaitAsync(Patience);
        time.Advance(TimeSpan.FromHours(24));
        var second = await passes.WaitAsync(Patience);
        await job.StopAsync(CancellationToken.None);

        Assert.That(first && second, Is.True);
    }

    private static DigestQueueJob Job(IDigestQueue queue, TimeProvider time) =>
        new(queue, Options.Create(new DigestOptions()), time, NullLogger<DigestQueueJob>.Instance);

    private static readonly string[] Disqualifiers =
        ["archived", "switched off", "agent off", "key refused", "budget spent", "no change", "a digest open"];

    private static DigestCandidate Without(string condition) => condition switch
    {
        "archived" => Runnable with { Archived = true },
        "switched off" => Runnable with { DailyDigest = false },
        "agent off" => Runnable with { Enabled = false },
        "key refused" => Runnable with { KeyRefused = true },
        "budget spent" => Runnable with { TokensThisMonth = 1_000 },
        "no change" => Runnable with { ChangedSinceYesterday = false },
        "a digest open" => Runnable with { DigestOpen = true },
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, "Not a condition."),
    };
}
