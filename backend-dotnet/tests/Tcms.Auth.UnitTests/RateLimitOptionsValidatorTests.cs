using Tcms.Auth.Limits;

namespace Tcms.Auth.UnitTests;

/// <summary>
/// A configuration that cannot mean what it says is refused at start. Ported from the <c>Configuration</c> group of
/// <c>backend/src/test/java/com/tcms/auth/TokenRateLimiterTest.java</c> and the
/// <c>UnauthenticatedLimitProperties</c> constructor checks.
/// </summary>
[TestFixture]
public sealed class RateLimitOptionsValidatorTests
{
    [Test]
    public void Should_Start_When_TheDefaultsAreUsed()
    {
        Assert.That(new RateLimitOptionsValidator().Validate(null, new RateLimitOptions()).Succeeded, Is.True);
    }

    [TestCase(0, 10, "RequestsPerMinute must be at least 1")]
    [TestCase(60, 0, "Burst must be at least 1")]
    [TestCase(60, 61, "must not exceed Tcms:RateLimit:RequestsPerMinute")]
    public void Should_RefuseToStart_When_TheTokenBucketCannotMeanWhatItSays(int perMinute, int burst, string expected)
    {
        var options = new RateLimitOptions { RequestsPerMinute = perMinute, Burst = burst };

        Assert.That(new RateLimitOptionsValidator().Validate(null, options).FailureMessage, Does.Contain(expected));
    }

    [Test]
    public void Should_RefuseToStart_When_TheLockIsLongerThanItsCap()
    {
        var options = new RateLimitOptions
        {
            Unauthenticated = new UnauthenticatedLimitOptions { AccountLockout = TimeSpan.FromHours(25), MaxLockout = TimeSpan.FromHours(24) },
        };

        Assert.That(new RateLimitOptionsValidator().Validate(null, options).FailureMessage, Does.Contain("must not exceed MaxLockout"));
    }

    [Test]
    public void Should_ReportEveryFailure_When_SeveralSettingsAreWrong()
    {
        var options = new RateLimitOptions
        {
            MaxTrackedTokens = 0,
            SignInAttempts = 0,
            SignInLockout = TimeSpan.Zero,
            Unauthenticated = new UnauthenticatedLimitOptions { AccountWindow = TimeSpan.Zero, MaxTrackedKeys = 0 },
        };

        Assert.That(new RateLimitOptionsValidator().Validate(null, options).Failures, Has.Exactly(5).Items);
    }
}
