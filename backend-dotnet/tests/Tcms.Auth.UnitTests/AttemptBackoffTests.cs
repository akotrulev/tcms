using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Tcms.Auth.Limits;

namespace Tcms.Auth.UnitTests;

/// <summary>Lock after N, double on repeat, never past the cap. Ported from <c>backend/src/test/java/com/tcms/auth/AttemptBackoffTest.java</c>.</summary>
[TestFixture]
public sealed class AttemptBackoffTests
{
    private const string Key = "victim@example.test";

    private FakeTimeProvider clock = null!;
    private AttemptBackoff<string> backoff = null!;

    [SetUp]
    public void StartTheClock()
    {
        clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 3, 10, 0, 0, TimeSpan.Zero));
        backoff = Backoff(attempts: 5, maxTracked: 1000);
    }

    [Test]
    public void Should_RefuseTheSixthWithTheLocksRemainingTime_When_FiveAttemptsWereVerified()
    {
        Attempts(5);

        var sixth = backoff.Acquire(Key).Decision;
        clock.Advance(TimeSpan.FromMinutes(10));
        var later = backoff.Acquire(Key).Decision;

        Assert.Multiple(() =>
        {
            Assert.That(sixth.Allowed, Is.False);
            Assert.That(sixth.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(15)));
            Assert.That(later.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(5)), "the wait shrinks, and refused attempts do not extend it");
        });
    }

    [Test]
    public void Should_LeaveAnotherKeyUntouched_When_OneKeyIsLocked()
    {
        Attempts(5);

        Assert.Multiple(() =>
        {
            Assert.That(backoff.Acquire(Key).Decision.Allowed, Is.False);
            Assert.That(backoff.Acquire("someone-else@example.test").Decision.Allowed, Is.True);
        });
    }

    [Test]
    public void Should_CountTheAttempt_When_ItStartsRatherThanWhenItFails()
    {
        for (var i = 0; i < 5; i++)
        {
            backoff.Acquire(Key);
        }

        Assert.That(backoff.Acquire(Key).Decision.Allowed, Is.False);
    }

    [Test]
    public void Should_NeverLock_When_AttemptsAreSpreadWiderThanTheWindow()
    {
        Attempts(4);
        clock.Advance(TimeSpan.FromMinutes(15));
        Attempts(4);

        Assert.That(backoff.Acquire(Key).Decision.Allowed, Is.True, "the fifth of a new window");
    }

    [Test]
    public void Should_VerifyTheNextAttempt_When_TheLockHasRun()
    {
        Attempts(5);
        clock.Advance(TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1));
        var justBefore = backoff.Acquire(Key).Decision.Allowed;
        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(justBefore, Is.False);
            Assert.That(backoff.Acquire(Key).Decision.Allowed, Is.True);
        });
    }

    [Test]
    public void Should_ForgetTheDoubling_When_ASuccessFollowsTheLock()
    {
        Attempts(5);
        clock.Advance(TimeSpan.FromMinutes(15));
        Attempts(1);
        backoff.Succeeded(Key);
        Attempts(5);

        Assert.That(backoff.Acquire(Key).Decision.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(15)), "the first lock, not the second");
    }

    [Test]
    public void Should_NeverComeNearALock_When_AMistypedPasswordIsFollowedByTheRightOne()
    {
        Attempts(4);
        backoff.Succeeded(Key);
        Attempts(4);

        Assert.That(backoff.Acquire(Key).Decision.Allowed, Is.True);
    }

    [Test]
    public void Should_HandBackTheAttempt_When_ItIsReleased()
    {
        Attempts(4);
        backoff.Acquire(Key).Release();

        Assert.Multiple(() =>
        {
            Assert.That(backoff.Acquire(Key).Decision.Allowed, Is.True, "the released attempt did not count, so this is the fifth");
            Assert.That(backoff.Acquire(Key).Decision.Allowed, Is.False);
        });
    }

    [Test]
    public void Should_TrackNothing_When_TheVeryFirstAttemptIsReleased()
    {
        backoff.Acquire(Key).Release();

        Assert.That(backoff.Tracked, Is.Zero);
    }

    [Test]
    public void Should_KeepTheCount_When_ARefusedAttemptIsReleased()
    {
        Attempts(5);
        backoff.Acquire(Key).Release();

        Assert.That(backoff.Acquire(Key).Decision.Allowed, Is.False, "a refusal has nothing to hand back");
    }

    [Test]
    public void Should_LeaveAMovedCount_When_AStaleTicketIsReleased()
    {
        var stale = backoff.Acquire(Key);
        Attempts(4);
        stale.Release();

        Assert.That(backoff.Acquire(Key).Decision.Allowed, Is.False, "errs toward the lock: the stale ticket restored nothing");
    }

    [TestCase(1, 15)]
    [TestCase(2, 30)]
    [TestCase(3, 60)]
    [TestCase(4, 120)]
    public void Should_DoubleEachRepeatLock_When_TheKeyKeepsFailing(int lockNumber, int expectedMinutes)
    {
        for (var served = 1; served < lockNumber; served++)
        {
            Attempts(5);
            clock.Advance(backoff.Acquire(Key).Decision.RetryAfter ?? TimeSpan.Zero);
        }

        Attempts(5);

        Assert.That(backoff.Acquire(Key).Decision.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(expectedMinutes)), $"lock {lockNumber}");
    }

    [Test]
    public void Should_NeverExceedTheCap_When_ManyLocksCameBefore()
    {
        for (var served = 0; served < 12; served++)
        {
            Attempts(5);
            clock.Advance(backoff.Acquire(Key).Decision.RetryAfter ?? TimeSpan.Zero);
        }

        Attempts(5);

        Assert.That(backoff.Acquire(Key).Decision.RetryAfter, Is.EqualTo(TimeSpan.FromHours(24)));
    }

    [TestCase(0, 15)]
    [TestCase(3, 120)]
    [TestCase(int.MaxValue, 1440)]
    public void Should_BoundTheArithmetic_When_TheExponentIsLarge(int locksServed, int expectedMinutes)
    {
        Assert.That(backoff.LockFor(locksServed), Is.EqualTo(TimeSpan.FromMinutes(expectedMinutes)));
    }

    [Test]
    public void Should_RestartTheDoubling_When_TheKeyIsQuietForAWholeCapAfterItsLock()
    {
        Attempts(5);
        clock.Advance(TimeSpan.FromMinutes(15));
        Attempts(5);
        var second = backoff.Acquire(Key).Decision.RetryAfter;
        clock.Advance(TimeSpan.FromMinutes(30) + TimeSpan.FromHours(24));
        Attempts(5);

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.EqualTo(TimeSpan.FromMinutes(30)));
            Assert.That(backoff.Acquire(Key).Decision.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(15)));
        });
    }

    [Test]
    public void Should_EvictOnlyKeysIndistinguishableFromNeverSeen_When_TheMapIsAtItsCap()
    {
        var small = Backoff(attempts: 2, maxTracked: 2);
        small.Acquire("idle");
        small.Acquire("locked");
        small.Acquire("locked");
        clock.Advance(TimeSpan.FromMinutes(16));
        small.Acquire("new");
        var tracked = small.Tracked;
        clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Multiple(() =>
        {
            Assert.That(tracked, Is.EqualTo(2), "'idle' dropped, 'locked' kept, 'new' added");
            Assert.That(small.Acquire("locked").Decision.Allowed, Is.True, "its lock was served; its history survived eviction");
        });
    }

    [Test]
    public void Should_GrowPastTheCap_When_EveryTrackedKeyIsLive()
    {
        var small = Backoff(attempts: 2, maxTracked: 1);
        small.Acquire("first");
        small.Acquire("second");

        Assert.That(small.Tracked, Is.EqualTo(2), "an untracked key is an unlimited one");
    }

    private AttemptBackoff<string> Backoff(int attempts, int maxTracked) =>
        new("test", new BackoffPolicy(attempts, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15), TimeSpan.FromHours(24)),
            clock, maxTracked, NullLogger.Instance);

    private void Attempts(int count)
    {
        for (var i = 0; i < count; i++)
        {
            Assert.That(backoff.Acquire(Key).Decision.Allowed, Is.True, $"attempt {i + 1} of {count}");
        }
    }
}
