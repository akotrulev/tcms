using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Tcms.Auth.Limits;

namespace Tcms.Auth.UnitTests;

/// <summary>
/// The per-token bucket — burst, refill, and what a refused caller is told; the GCRA arithmetic under it. Ported from
/// <c>backend/src/test/java/com/tcms/auth/TokenRateLimiterTest.java</c> (its <c>Configuration</c> group is
/// <see cref="RateLimitOptionsValidatorTests"/>).
/// </summary>
[TestFixture]
public sealed class TokenRateLimiterTests
{
    private static readonly Guid One = Guid.Parse("d2000000-0000-4000-8000-000000000001");
    private static readonly Guid Two = Guid.Parse("d2000000-0000-4000-8000-000000000002");
    private static readonly Guid Three = Guid.Parse("d2000000-0000-4000-8000-000000000003");

    private FakeTimeProvider clock = null!;

    [SetUp]
    public void StartTheClock() => clock = new FakeTimeProvider(new DateTimeOffset(2026, 8, 8, 12, 0, 0, TimeSpan.Zero));

    [Test]
    public void Should_RefuseTheNextRequest_When_TheBurstIsSpent()
    {
        var limiter = Generous();
        for (var i = 0; i < 10; i++)
        {
            Assert.That(limiter.Check(One).Allowed, Is.True, $"request {i + 1} of the burst");
        }

        Assert.That(limiter.Check(One).Allowed, Is.False);
    }

    [Test]
    public void Should_LeaveAnotherTokensAllowance_When_OneTokenLoops()
    {
        var limiter = Generous();
        Spend(limiter, One, 20);

        Assert.That(limiter.Check(Two).Allowed, Is.True);
    }

    [Test]
    public void Should_RefillOnePermitAtATime_When_TimePasses()
    {
        var limiter = Generous();
        Spend(limiter, One, 10);
        clock.Advance(TimeSpan.FromMilliseconds(999));
        var early = limiter.Check(One).Allowed;
        clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(early, Is.False, "999 ms is not yet a permit at one per second");
            Assert.That(limiter.Check(One).Allowed, Is.True);
            Assert.That(limiter.Check(One).Allowed, Is.False, "and that permit was the only one earned");
        });
    }

    [Test]
    public void Should_NeverRefillPastCapacity_When_TheTokenIsIdleForLong()
    {
        var limiter = Generous();
        Spend(limiter, One, 10);
        clock.Advance(TimeSpan.FromHours(1));
        Spend(limiter, One, 10);

        Assert.That(limiter.Check(One).Allowed, Is.False);
    }

    [Test]
    public void Should_AddNothing_When_TheClockStepsBackwards()
    {
        var bucket = new GcraBucket(10, 60);
        var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        for (var i = 0; i < 10; i++)
        {
            bucket.Spend(now);
        }

        Assert.That(bucket.Spend(now - (long)TimeSpan.FromMinutes(5).TotalMilliseconds).Allowed, Is.False);
    }

    [Test]
    public void Should_AccumulateFractionsOfAPermit_When_TheCallerPollsFasterThanTheRate()
    {
        var limiter = Generous();
        Spend(limiter, One, 10);
        for (var i = 0; i < 9; i++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(100));
            Assert.That(limiter.Check(One).Allowed, Is.False, $"100 ms × {i + 1} is not yet a whole permit");
        }

        clock.Advance(TimeSpan.FromMilliseconds(100));

        Assert.That(limiter.Check(One).Allowed, Is.True);
    }

    [Test]
    public void Should_RoundTheWaitUp_When_ItIsNotAWholeSecond()
    {
        var limiter = Limiter(requestsPerMinute: 40, burst: 10);
        Spend(limiter, One, 10);

        Assert.That(limiter.Check(One).RetryAfter, Is.EqualTo(TimeSpan.FromSeconds(2)));
    }

    [Test]
    public void Should_NeverSayZero_When_TheWaitIsUnderASecond()
    {
        var limiter = Limiter(requestsPerMinute: 60_000, burst: 10);
        Spend(limiter, One, 10);

        Assert.That(limiter.Check(One).RetryAfter, Is.EqualTo(TimeSpan.FromSeconds(1)));
    }

    [Test]
    public void Should_CarryNoWait_When_TheRequestIsAllowed()
    {
        Assert.That(Generous().Check(One).RetryAfter, Is.Null);
    }

    [Test]
    public void Should_CountAndRememberNothing_When_Disabled()
    {
        var limiter = new TokenRateLimiter(LimitOptions.Of(enabled: false, requestsPerMinute: 60, burst: 10), clock, NullLogger<TokenRateLimiter>.Instance);
        for (var i = 0; i < 100; i++)
        {
            Assert.That(limiter.Check(One).Allowed, Is.True);
        }

        Assert.That(limiter.TrackedTokens, Is.Zero);
    }

    [Test]
    public void Should_ForgetAFullBucketAndKeepAPartialOne_When_TheMapIsAtItsCap()
    {
        var limiter = new TokenRateLimiter(
            LimitOptions.Of(requestsPerMinute: 60, burst: 10, maxTrackedTokens: 2), clock, NullLogger<TokenRateLimiter>.Instance);
        limiter.Check(One);
        limiter.Check(Two);
        clock.Advance(TimeSpan.FromMinutes(1));
        limiter.Check(One);
        limiter.Check(Three);
        var tracked = limiter.TrackedTokens;
        Spend(limiter, One, 9);

        Assert.Multiple(() =>
        {
            Assert.That(tracked, Is.EqualTo(2));
            Assert.That(limiter.Check(One).Allowed, Is.False, "One kept the permit it had already spent");
        });
    }

    [TestCase(3, 6, 4, 10)]
    [TestCase(10, 7, 11, 9)]
    public void Should_StateTheGcraWait_When_TheBurstIsSpent(int burst, int perMinute, int requests, int expectedSeconds)
    {
        var bucket = new GcraBucket(burst, perMinute);
        var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        var last = RateDecision.Allow;
        for (var i = 0; i < requests; i++)
        {
            last = bucket.Spend(now);
        }

        Assert.That(last.RetryAfter, Is.EqualTo(TimeSpan.FromSeconds(expectedSeconds)));
    }

    [Test]
    public void Should_FillButNeverOverfill_When_PermitsAreRefunded()
    {
        var bucket = new GcraBucket(2, 60);
        var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        bucket.Refund();
        bucket.Spend(now);
        bucket.Refund();
        bucket.Refund();

        Assert.Multiple(() =>
        {
            Assert.That(bucket.IsFullAt(now), Is.True);
            Assert.That(bucket.Spend(now).Allowed, Is.True);
            Assert.That(bucket.Spend(now).Allowed, Is.True);
            Assert.That(bucket.Spend(now).Allowed, Is.False, "two refunds into a full bucket bought nothing");
        });
    }

    private TokenRateLimiter Generous() => Limiter(requestsPerMinute: 60, burst: 10);

    private TokenRateLimiter Limiter(int requestsPerMinute, int burst) =>
        new(LimitOptions.Of(requestsPerMinute: requestsPerMinute, burst: burst, maxTrackedTokens: 1000), clock, NullLogger<TokenRateLimiter>.Instance);

    private static void Spend(TokenRateLimiter limiter, Guid token, int count)
    {
        for (var i = 0; i < count; i++)
        {
            limiter.Check(token);
        }
    }
}
