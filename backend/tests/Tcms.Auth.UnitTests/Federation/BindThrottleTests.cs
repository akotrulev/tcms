using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Tcms.Auth.Ldap;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>Ported from <c>backend/src/test/java/com/tcms/auth/BindThrottleTest.java</c>.</summary>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class BindThrottleTests
{
    private static readonly Guid Provider = Guid.Parse("01a281a4-0000-7000-8000-000000000001");
    private static readonly Guid OtherProvider = Guid.Parse("01a281a4-0000-7000-8000-000000000002");

    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));

    private BindThrottle NewThrottle() =>
        new(Options.Create(new LdapOptions { MaxBindAttempts = 3, BindLockout = TimeSpan.FromSeconds(60) }), clock);

    private static BindThrottle FailedThrice(BindThrottle throttle, Guid provider, string? identifier)
    {
        throttle.RecordFailure(provider, identifier);
        throttle.RecordFailure(provider, identifier);
        throttle.RecordFailure(provider, identifier);
        return throttle;
    }

    [Test]
    public void Should_AllowABind_When_NothingFailedYet() =>
        Assert.That(NewThrottle().MayBind(Provider, "kim@acme.test"), Is.True);

    [Test]
    public void Should_AllowABind_When_FailuresAreBelowTheLimit()
    {
        var throttle = NewThrottle();
        throttle.RecordFailure(Provider, "kim@acme.test");
        throttle.RecordFailure(Provider, "kim@acme.test");

        Assert.That(throttle.MayBind(Provider, "kim@acme.test"), Is.True);
    }

    [Test]
    public void Should_RefuseABind_When_TheLimitIsReached() =>
        Assert.That(FailedThrice(NewThrottle(), Provider, "kim@acme.test").MayBind(Provider, "kim@acme.test"), Is.False);

    [Test]
    public void Should_CountOneAddress_When_ItsCaseDiffers() =>
        Assert.That(FailedThrice(NewThrottle(), Provider, "Kim@Acme.Test").MayBind(Provider, "kim@acme.test"), Is.False);

    [Test]
    public void Should_KeepProvidersApart_When_OneIsLockedOut() =>
        Assert.That(FailedThrice(NewThrottle(), Provider, "kim@acme.test").MayBind(OtherProvider, "kim@acme.test"), Is.True);

    [Test]
    public void Should_AllowAgain_When_TheLockoutHasPassed()
    {
        var throttle = FailedThrice(NewThrottle(), Provider, "kim@acme.test");
        clock.Advance(TimeSpan.FromSeconds(61));

        Assert.Multiple(() =>
        {
            Assert.That(throttle.MayBind(Provider, "kim@acme.test"), Is.True, "allowed");
            Assert.That(throttle.Tracked, Is.Zero, "and forgotten");
        });
    }

    [Test]
    public void Should_StartAFreshCount_When_AFailureFollowsAnExpiredWindow()
    {
        var throttle = FailedThrice(NewThrottle(), Provider, "kim@acme.test");
        clock.Advance(TimeSpan.FromSeconds(61));
        throttle.RecordFailure(Provider, "kim@acme.test");

        Assert.That(throttle.MayBind(Provider, "kim@acme.test"), Is.True);
    }

    [Test]
    public void Should_ForgetTheFailures_When_ABindSucceeds()
    {
        var throttle = FailedThrice(NewThrottle(), Provider, "kim@acme.test");
        throttle.RecordSuccess(Provider, "kim@acme.test");

        Assert.That(throttle.MayBind(Provider, "kim@acme.test"), Is.True);
    }

    [Test]
    public void Should_CountANullAddressAsOne_When_ItFails() =>
        Assert.That(FailedThrice(NewThrottle(), Provider, null).MayBind(Provider, null), Is.False);

    [Test]
    public void Should_SweepExpiredEntries_When_TheTrackedLimitIsReached()
    {
        var throttle = NewThrottle();
        foreach (var index in Enumerable.Range(0, BindThrottle.MaxTracked))
        {
            throttle.RecordFailure(Provider, $"guess-{index}@acme.test");
        }

        clock.Advance(TimeSpan.FromSeconds(61));
        throttle.RecordFailure(Provider, "fresh@acme.test");

        Assert.That(throttle.Tracked, Is.EqualTo(1));
    }
}
