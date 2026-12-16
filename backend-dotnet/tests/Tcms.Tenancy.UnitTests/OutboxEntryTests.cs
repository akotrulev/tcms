using Microsoft.Extensions.Time.Testing;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

/// <summary>
/// The retry ledger's arithmetic on one row: the claim's lease, the backoff after a failure, the ceiling, and the
/// terminal transitions — driven by a <see cref="FakeTimeProvider"/>, never a wait.
/// </summary>
[TestFixture]
public sealed class OutboxEntryTests
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000a001");
    private static readonly Guid Row = Guid.Parse("0193f000-0000-7000-8000-0000000000e1");
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    private static readonly DateTimeOffset Start = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private FakeTimeProvider time = new(Start);

    [SetUp]
    public void StartTheClock() => time = new FakeTimeProvider(Start);

    private static OutboxOptions Options(int maxAttempts, params int[] backoffMinutes)
    {
        var options = new OutboxOptions { MaxAttempts = maxAttempts, Lease = Lease };
        foreach (var minutes in backoffMinutes)
        {
            options.Backoff.Add(TimeSpan.FromMinutes(minutes));
        }

        return options;
    }

    private static DateTimeOffset DueAt(OutboxEntry entry) =>
        entry.NextAttemptAt is { } due ? new DateTimeOffset(due, TimeSpan.Zero) : throw new InvalidOperationException("The row left the due index.");

    private OutboxEntry NewEntry() =>
        OutboxEntry.Pending(Row, Acme, "case", aggregateId: null, "test.handled", """{"note":"x"}""", time.GetUtcNow());

    [Test]
    public void Should_SetEveryColumn_When_AnEventIsRecorded()
    {
        var entry = NewEntry();

        Assert.Multiple(() =>
        {
            Assert.That(entry.Id, Is.EqualTo(Row));
            Assert.That(entry.CompanyId, Is.EqualTo(Acme));
            Assert.That(entry.AggregateType, Is.EqualTo("case"));
            Assert.That(entry.AggregateId, Is.Null);
            Assert.That(entry.EventType, Is.EqualTo("test.handled"));
            Assert.That(entry.Payload, Is.EqualTo("""{"note":"x"}"""));
            Assert.That(entry.Status, Is.EqualTo(OutboxStatus.Pending));
            Assert.That(entry.Attempts, Is.Zero);
            Assert.That(entry.NextAttemptAt, Is.EqualTo(time.GetUtcNow().UtcDateTime), "due at once, never null while pending");
            Assert.That(entry.NextAttemptAt?.Kind, Is.EqualTo(DateTimeKind.Utc), "Npgsql refuses a non-UTC timestamptz");
            Assert.That(entry.CreatedAt, Is.EqualTo(time.GetUtcNow().UtcDateTime));
            Assert.That(entry.LastError, Is.Null);
        });
    }

    [Test]
    public void Should_CountTheAttemptAndLeaseTheRow_When_Claimed()
    {
        var entry = NewEntry();

        var claimed = entry.TryClaim(time.GetUtcNow(), Lease);

        Assert.Multiple(() =>
        {
            Assert.That(claimed, Is.True);
            Assert.That(entry.Attempts, Is.EqualTo(1));
            Assert.That(entry.Status, Is.EqualTo(OutboxStatus.Pending), "a SENDING status is one only a live process can leave");
            Assert.That(entry.NextAttemptAt, Is.EqualTo((time.GetUtcNow() + Lease).UtcDateTime));
        });
    }

    [Test]
    public void Should_RefuseASecondClaim_When_TheLeaseHasNotRunOut()
    {
        var entry = NewEntry();
        entry.TryClaim(time.GetUtcNow(), Lease);
        time.Advance(Lease - TimeSpan.FromSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(entry.TryClaim(time.GetUtcNow(), Lease), Is.False);
            Assert.That(entry.Attempts, Is.EqualTo(1), "a refused claim changes nothing");
        });
    }

    [Test]
    public void Should_AllowTheClaimAgain_When_TheLeaseRunsOut()
    {
        var entry = NewEntry();
        entry.TryClaim(time.GetUtcNow(), Lease);
        time.Advance(Lease);

        Assert.Multiple(() =>
        {
            Assert.That(entry.TryClaim(time.GetUtcNow(), Lease), Is.True, "a process that died mid-attempt costs one lease");
            Assert.That(entry.Attempts, Is.EqualTo(2));
        });
    }

    [Test]
    public void Should_RefuseTheClaim_When_TheRowIsNoLongerPending()
    {
        var entry = NewEntry();
        entry.Succeeded();

        Assert.That(entry.TryClaim(time.GetUtcNow(), Lease), Is.False);
    }

    [Test]
    public void Should_ScheduleTheNextAttemptAfterItsRung_When_AnAttemptBelowTheCeilingFails()
    {
        var entry = NewEntry();
        var options = Options(maxAttempts: 3, 1, 5);
        entry.TryClaim(time.GetUtcNow(), Lease);
        time.Advance(TimeSpan.FromSeconds(30));

        entry.Failed(time.GetUtcNow(), "InvalidOperationException: the relay is down", options);

        Assert.Multiple(() =>
        {
            Assert.That(entry.Status, Is.EqualTo(OutboxStatus.Pending));
            Assert.That(entry.NextAttemptAt, Is.EqualTo((time.GetUtcNow() + TimeSpan.FromMinutes(1)).UtcDateTime), "the first rung after attempt 1, from the failure");
            Assert.That(entry.LastError, Is.EqualTo("InvalidOperationException: the relay is down"));
        });
    }

    [Test]
    public void Should_WalkTheLadderAndRepeatItsLastRung_When_AttemptsKeepFailing()
    {
        var entry = NewEntry();
        var options = Options(maxAttempts: 5, 1, 5);
        var waits = new List<TimeSpan>();
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            time.SetUtcNow(DueAt(entry));
            entry.TryClaim(time.GetUtcNow(), Lease);
            entry.Failed(time.GetUtcNow(), "down", options);
            waits.Add(DueAt(entry) - time.GetUtcNow());
        }

        Assert.That(waits, Is.EqualTo(new[] { TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(5) }));
    }

    [Test]
    public void Should_StopAtFailed_When_TheCeilingIsReached()
    {
        var entry = NewEntry();
        var options = Options(maxAttempts: 2, 0);
        entry.TryClaim(time.GetUtcNow(), Lease);
        entry.Failed(time.GetUtcNow(), "down", options);
        entry.TryClaim(time.GetUtcNow(), Lease);

        entry.Failed(time.GetUtcNow(), "still down", options);

        Assert.Multiple(() =>
        {
            Assert.That(entry.Status, Is.EqualTo(OutboxStatus.Failed));
            Assert.That(entry.Attempts, Is.EqualTo(2));
            Assert.That(entry.NextAttemptAt, Is.Null, "a terminal row leaves the due index");
            Assert.That(entry.LastError, Is.EqualTo("still down"));
        });
    }

    [Test]
    public void Should_ClearTheErrorAndTheSchedule_When_Delivered()
    {
        var entry = NewEntry();
        entry.TryClaim(time.GetUtcNow(), Lease);
        entry.RetryAt(time.GetUtcNow(), "down");

        entry.Succeeded();

        Assert.Multiple(() =>
        {
            Assert.That(entry.Status, Is.EqualTo(OutboxStatus.Sent));
            Assert.That(entry.LastError, Is.Null);
            Assert.That(entry.NextAttemptAt, Is.Null);
        });
    }

    [Test]
    public void Should_KeepTheFirstTwoThousandCharacters_When_TheErrorIsLonger()
    {
        var entry = NewEntry();

        entry.Stopped(OutboxStatus.Dead, new string('e', OutboxEntry.MaxErrorLength + 500));

        Assert.Multiple(() =>
        {
            Assert.That(entry.Status, Is.EqualTo(OutboxStatus.Dead));
            Assert.That(entry.LastError, Has.Length.EqualTo(OutboxEntry.MaxErrorLength));
        });
    }

    [TestCase(OutboxStatus.Pending)]
    [TestCase(OutboxStatus.Sent)]
    public void Should_Refuse_When_StoppingAtANonTerminalStatus(string status)
    {
        Assert.That(() => NewEntry().Stopped(status, "x"), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Should_CarryTheRowsCompanyAndPayload_When_MadeIntoAMessage()
    {
        var message = NewEntry().ToMessage();

        Assert.That(message, Is.EqualTo(new OutboxMessage(Acme, "case", null, "test.handled", """{"note":"x"}""")));
    }
}
