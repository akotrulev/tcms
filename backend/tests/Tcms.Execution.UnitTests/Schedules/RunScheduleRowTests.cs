using Tcms.Execution.Schedules;
using Tcms.Execution.UnitTests.Runs;
using ScheduleRow = Tcms.Execution.Persistence.RunSchedule;

namespace Tcms.Execution.UnitTests.Schedules;

/// <summary>What each write moves on the row, and that <c>lock_version</c> moves once per write.</summary>
[TestFixture]
public sealed class RunScheduleRowTests
{
    private static readonly DateTimeOffset Then = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Then.AddHours(1);
    private static readonly RunScheduleEdit Edit = new("Nightly", "0 0 3 * * *", "UTC", "{}", null, null, true);

    [Test]
    public void Should_NameTheOwnerAsAuthorityAndEditor_When_Created()
    {
        var created = Created();

        Assert.Multiple(() =>
        {
            Assert.That(created.CreatedBy, Is.EqualTo(TestIds.Of(4)));
            Assert.That(created.UpdatedBy, Is.EqualTo(TestIds.Of(4)));
            Assert.That(created.CreatedAt, Is.EqualTo(Then.UtcDateTime));
            Assert.That(created.NextFireAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(created.LockVersion, Is.Zero);
        });
    }

    [Test]
    public void Should_KeepTheOwnerAndBumpOnce_When_Replaced()
    {
        var row = Created();

        row.Replace(Edit with { Name = "Weekly", Enabled = false }, null, TestIds.Of(5), Later);

        Assert.Multiple(() =>
        {
            Assert.That(row.Name, Is.EqualTo("Weekly"));
            Assert.That(row.Enabled, Is.False);
            Assert.That(row.NextFireAt, Is.Null);
            Assert.That(row.CreatedBy, Is.EqualTo(TestIds.Of(4)));
            Assert.That(row.UpdatedBy, Is.EqualTo(TestIds.Of(5)));
            Assert.That(row.UpdatedAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(row.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_LeaveLastFiredAtAndUpdatedAt_When_AFireFails()
    {
        var row = Created();

        row.RecordFireFailure("no run", Later);

        Assert.Multiple(() =>
        {
            Assert.That(row.LastFireError, Is.EqualTo("no run"));
            Assert.That(row.LastFiredAt, Is.Null);
            Assert.That(row.UpdatedAt, Is.EqualTo(Then.UtcDateTime));
            Assert.That(row.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_ClearTheError_When_AFireMakesARun()
    {
        var row = Created();
        row.RecordFireFailure("no run", Later);

        row.RecordFire(TestIds.Of(9), Later, null);

        Assert.Multiple(() =>
        {
            Assert.That(row.LastRunId, Is.EqualTo(TestIds.Of(9)));
            Assert.That(row.LastFiredAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(row.LastFireError, Is.Null);
            Assert.That(row.NextFireAt, Is.Null);
            Assert.That(row.LockVersion, Is.EqualTo(2));
        });
    }

    private static ScheduleRow Created() =>
        ScheduleRow.Create(TestIds.Of(1), TestIds.Of(2), TestIds.Of(3), Edit, Later, TestIds.Of(4), Then);
}
