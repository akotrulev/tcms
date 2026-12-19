using Tcms.Time.Persistence;

namespace Tcms.Time.UnitTests;

[TestFixture]
public sealed class TimesheetPeriodTests
{
    private static readonly Guid Manager = new("00000000-0000-0000-0000-0000000000b1");
    private static readonly DateTimeOffset Opened = new(2026, 9, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Submitted = Opened.AddDays(14);
    private static readonly DateTimeOffset Decided = Opened.AddDays(16);

    private static TimesheetPeriod Open() => TimesheetPeriod.Open(
        new Guid("00000000-0000-0000-0000-0000000000a1"),
        new Guid("00000000-0000-0000-0000-0000000000c1"),
        new Guid("00000000-0000-0000-0000-0000000000d1"),
        Periods.Containing(new DateOnly(2026, 9, 7)),
        Opened);

    [Test]
    public void Should_BeEditable_When_ItIsOpened() =>
        Assert.That((Open().State, Open().IsEditable()), Is.EqualTo(("OPEN", true)));

    [Test]
    public void Should_LockThePeriod_When_ItIsSubmitted()
    {
        var period = Open();

        period.Submit(Submitted);

        Assert.Multiple(() =>
        {
            Assert.That(period.State, Is.EqualTo("SUBMITTED"));
            Assert.That(period.IsEditable(), Is.False);
            Assert.That(period.SubmittedAt, Is.EqualTo(Submitted.UtcDateTime));
            Assert.That(period.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_RecordWhoDecided_When_ItIsApproved()
    {
        var period = Open();
        period.Submit(Submitted);

        period.Approve(Manager, Decided);

        Assert.Multiple(() =>
        {
            Assert.That(period.State, Is.EqualTo("APPROVED"));
            Assert.That(period.IsEditable(), Is.False);
            Assert.That((period.DecidedBy, period.DecidedAt), Is.EqualTo(((Guid?)Manager, (DateTime?)Decided.UtcDateTime)));
        });
    }

    [Test]
    public void Should_UnlockWithTheNote_When_ItIsRejected()
    {
        var period = Open();
        period.Submit(Submitted);

        period.Reject(Manager, "split it", Decided);

        Assert.Multiple(() =>
        {
            Assert.That(period.State, Is.EqualTo("REJECTED"));
            Assert.That(period.IsEditable(), Is.True);
            Assert.That(period.DecisionNote, Is.EqualTo("split it"));
            Assert.That(period.DecidedBy, Is.EqualTo(Manager));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Should_ClearTheDecisionButKeepTheNote_When_ARejectedPeriodIsSubmittedAgain(bool withdrawn)
    {
        var period = Open();
        period.Submit(Submitted);
        period.Reject(Manager, "split it", Decided);

        Action again = withdrawn
            ? () => period.WithdrawRejection(Decided.AddDays(1))
            : () => period.Submit(Decided.AddDays(1));
        again();

        Assert.Multiple(() =>
        {
            Assert.That(period.State, Is.EqualTo("SUBMITTED"));
            Assert.That(period.DecidedBy, Is.Null);
            Assert.That(period.DecidedAt, Is.Null);
            Assert.That(period.DecisionNote, Is.EqualTo("split it"));
            Assert.That(period.LockVersion, Is.EqualTo(3));
        });
    }
}
