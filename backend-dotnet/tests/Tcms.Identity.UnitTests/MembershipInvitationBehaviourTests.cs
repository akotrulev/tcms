using Tcms.Identity.Persistence;

namespace Tcms.Identity.UnitTests;

/// <summary>Single use rests on the consumed stamp; expiry is exclusive; every change bumps the lock version.</summary>
[TestFixture]
public sealed class MembershipInvitationBehaviourTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static MembershipInvitation Issued() => MembershipInvitation.Issue(
        Guid.Parse("01938a00-0000-7000-8000-000000000010"),
        Guid.Parse("01938a00-0000-7000-8000-000000000011"),
        Guid.Parse("01938a00-0000-7000-8000-000000000012"),
        "digest",
        Now.AddDays(7),
        null,
        Now);

    [Test]
    public void Should_BeRedeemable_When_ItIsFreshAndUnspent()
    {
        Assert.That(Issued().IsRedeemable(Now), Is.True);
    }

    [Test]
    public void Should_StopBeingRedeemable_When_ItsExpiryIsReached()
    {
        Assert.That(Issued().IsRedeemable(Now.AddDays(7)), Is.False);
    }

    [Test]
    public void Should_StopBeingRedeemableAndBumpTheVersion_When_Consumed()
    {
        var invitation = Issued();
        var before = invitation.LockVersion;

        invitation.Consume(Now);

        Assert.Multiple(() =>
        {
            Assert.That(invitation.IsRedeemable(Now), Is.False);
            Assert.That(invitation.ConsumedAt, Is.EqualTo(Now.UtcDateTime));
            Assert.That(invitation.LockVersion, Is.EqualTo(before + 1));
        });
    }

    [Test]
    public void Should_Refuse_When_ConsumedTwice()
    {
        var invitation = Issued();
        invitation.Consume(Now);

        Assert.Throws<InvalidOperationException>(() => invitation.Consume(Now));
    }
}
