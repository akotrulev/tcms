using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Tcms.Auth.Limits;

namespace Tcms.Auth.UnitTests;

/// <summary>Per account, per address, and a global ceiling on failures. Ported from <c>backend/src/test/java/com/tcms/auth/SignInGuardTest.java</c>.</summary>
[TestFixture]
public sealed class SignInGuardTests
{
    private const string Victim = "victim@example.test";

    private FakeTimeProvider clock = null!;

    [SetUp]
    public void StartTheClock() => clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 3, 10, 0, 0, TimeSpan.Zero));

    [Test]
    public void Should_RefuseFromTheSixthWithRetryAfter_When_OneAccountGetsTenWrongPasswords()
    {
        var guard = Guard(enabled: true);
        var first = Enumerable.Range(0, 5).Select(_ => guard.Admit(Victim, null)).ToList();
        var next = Enumerable.Range(0, 5).Select(_ => guard.Admit(Victim, null)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.All.InstanceOf<SignInAdmitted>());
            Assert.That(next.Cast<SignInRefused>().Select(refused => refused.Limit), Is.All.EqualTo(SignInGuard.AccountLimit));
            Assert.That(next.Cast<SignInRefused>().Select(refused => refused.RetryAfter), Is.All.EqualTo(TimeSpan.FromMinutes(15)));
            Assert.That(guard.Admit("colleague@example.test", null), Is.InstanceOf<SignInAdmitted>(), "a different account still gets in");
        });
    }

    [Test]
    public void Should_KeyTheAddressAsTyped_When_CaseAndPaddingDiffer()
    {
        var guard = Guard(enabled: true);
        foreach (var typed in new[] { "Victim@Example.TEST", "  victim@example.test ", "Victim@Example.TEST", "  victim@example.test ", "Victim@Example.TEST" })
        {
            guard.Admit(typed, null);
        }

        Assert.That(guard.Admit(Victim, null), Is.InstanceOf<SignInRefused>());
    }

    [Test]
    public void Should_StartAFreshCount_When_TheRightPasswordFollowsAServedLock()
    {
        var guard = Guard(enabled: true);
        Fail(guard, Victim, null, 5);
        clock.Advance(TimeSpan.FromMinutes(15));
        ((SignInAdmitted)guard.Admit(Victim, null)).Pass.Succeeded();

        Assert.That(Enumerable.Range(0, 5).Select(_ => guard.Admit(Victim, null)), Is.All.InstanceOf<SignInAdmitted>(),
            "a fresh count of five, not a doubled lock after one");
    }

    [Test]
    public void Should_SlowTheRunToTheCeiling_When_CredentialStuffingTriesManyAccountsOnce()
    {
        var guard = Guard(enabled: true);
        for (var i = 0; i < 10; i++)
        {
            Assert.That(guard.Admit($"account{i}@example.test", null), Is.InstanceOf<SignInAdmitted>());
        }

        var refusal = (SignInRefused)guard.Admit("account10@example.test", null);
        clock.Advance(TimeSpan.FromSeconds(6));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Limit, Is.EqualTo(SignInGuard.GlobalLimit));
            Assert.That(refusal.RetryAfter, Is.EqualTo(TimeSpan.FromSeconds(6)), "one failure's worth of refill at 10 a minute");
            Assert.That(guard.Admit("account10@example.test", null), Is.InstanceOf<SignInAdmitted>(), "slowed, not stopped");
        });
    }

    [Test]
    public void Should_LeaveTheCeilingEmpty_When_SignInsSucceed()
    {
        var guard = Guard(enabled: true);
        for (var i = 0; i < 50; i++)
        {
            var admission = guard.Admit($"user{i}@example.test", null);
            Assert.That(admission, Is.InstanceOf<SignInAdmitted>(), $"sign-in {i}");
            ((SignInAdmitted)admission).Pass.Succeeded();
        }
    }

    [Test]
    public void Should_NotDrainTheCeiling_When_ALockedAccountIsRefused()
    {
        var guard = Guard(enabled: true);
        Fail(guard, Victim, null, 105);

        Assert.That(Enumerable.Range(0, 5).Select(i => guard.Admit($"other{i}@example.test", null)), Is.All.InstanceOf<SignInAdmitted>(),
            "five failures spent, five left — the hundred refusals cost nothing");
    }

    [Test]
    public void Should_RefuseOneSourceSweepingAccounts_When_ItHasARealAddress()
    {
        var guard = Guard(enabled: true);
        for (var i = 0; i < 10; i++)
        {
            guard.Admit($"{i % 3}@example.test", "203.0.113.9");
        }

        clock.Advance(TimeSpan.FromMinutes(1));
        var refusal = guard.Admit("fresh@example.test", "203.0.113.9");

        Assert.Multiple(() =>
        {
            Assert.That(((SignInRefused)refusal).Limit, Is.EqualTo(SignInGuard.AddressLimit));
            Assert.That(guard.Admit("fresh@example.test", "198.51.100.4"), Is.InstanceOf<SignInAdmitted>(),
                "another address is unaffected, and the refused attempt never charged the account it named");
        });
    }

    [Test]
    public void Should_HandTheAddressItsAttemptBack_When_TheCeilingRefuses()
    {
        var guard = Guard(enabled: true);
        for (var i = 0; i < 10; i++)
        {
            guard.Admit($"a{i}@example.test", null);
        }

        var refusals = Enumerable.Range(0, 20).Select(i => guard.Admit($"b{i}@example.test", "198.51.100.4")).ToList();
        clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Multiple(() =>
        {
            Assert.That(refusals, Is.All.InstanceOf<SignInRefused>());
            Assert.That(guard.Admit("b@example.test", "198.51.100.4"), Is.InstanceOf<SignInAdmitted>(),
                "twenty global refusals did not use up the bystander's ten attempts");
        });
    }

    [Test]
    public void Should_CountNothing_When_Disabled()
    {
        var guard = Guard(enabled: false);

        Assert.That(Enumerable.Range(0, 100).Select(_ => guard.Admit(Victim, null)), Is.All.InstanceOf<SignInAdmitted>());
    }

    [TestCase(null, "")]
    [TestCase("  A@B.Test ", "a@b.test")]
    public void Should_NormaliseTheAccountKey_When_TheAddressIsTyped(string? typed, string expected)
    {
        Assert.That(SignInGuard.AccountKey(typed), Is.EqualTo(expected));
    }

    [Test]
    public void Should_BoundTheAccountKey_When_TheAddressIsLongerThanAnyRealOne()
    {
        Assert.That(SignInGuard.AccountKey(new string('a', 400)), Has.Length.EqualTo(320));
    }

    private SignInGuard Guard(bool enabled) =>
        new(
            LimitOptions.Of(
                enabled: enabled,
                unauthenticated: new UnauthenticatedLimitOptions
                {
                    AccountAttempts = 5,
                    AccountWindow = TimeSpan.FromMinutes(15),
                    AccountLockout = TimeSpan.FromMinutes(15),
                    MaxLockout = TimeSpan.FromHours(24),
                    FailedSignInsPerMinute = 10,
                    FailedSignInBurst = 10,
                }),
            clock,
            NullLogger<SignInGuard>.Instance);

    private static void Fail(SignInGuard guard, string? email, string? address, int count)
    {
        for (var i = 0; i < count; i++)
        {
            guard.Admit(email, address);
        }
    }
}
