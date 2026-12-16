using Microsoft.AspNetCore.TestHost;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// The outbox end to end — an event commits with its producer's work, is claimed under a lease, delivered to
/// every handler of its type, retried to a ceiling, and parked FAILED or DEAD; dispatch never crosses companies.
/// Ported from <c>backend/src/test/java/com/tcms/tenancy/OutboxDispatchTest.java</c>.
/// </summary>
/// <remarks>
/// <para>Red until B5: <c>IOutbox</c> is B3's stub, and the dispatcher, the claim and the handlers are reached
/// through <see cref="OutboxBinding"/>, which B5 binds (plan 025 D32). Every failure here is
/// <c>NotImplementedException("B5")</c>.</para>
/// <para>The fixture has its own host: <see cref="OutboxBinding.HostSettings"/> (no background loop, a two-rung
/// ladder with no backoff) and two handlers of one type. Both companies record the same type with the same
/// payload, so a dispatcher that crossed the boundary would deliver something that looks exactly right.</para>
/// <para>The Java "recording outside a transaction is refused" has no .NET subject: <c>Record</c> adds a row to
/// the caller's unit of work (D25), so nothing is written until that work commits — asserted here as
/// "a producer that never commits leaves no event".</para>
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class OutboxDispatchTests : DotnetOnlyTest
{
    private const string Handled = "test.handled";
    private const string Unclaimed = "test.unclaimed";

    private readonly RecordingOutboxHandler handler = new(Handled);
    private readonly CountingOutboxHandler second = new(Handled);
    private TcmsAppFactory? host;
    private Guid acme;
    private Guid globex;
    private Guid subject;

    private TcmsAppFactory Host => host ?? throw new InvalidOperationException("OneTimeSetUp has not started the host.");

    private OutboxFlow Outbox => new(Host, subject);

    private OutboxProbe Rows => new(Connections);

    [OneTimeSetUp]
    public void StartAHostWithTwoHandlers()
    {
        host = new TcmsAppFactory(
            Postgres.AppConnectionStringPooled,
            builder =>
            {
                foreach (var (key, value) in OutboxBinding.HostSettings)
                {
                    builder.UseSetting(key, value);
                }

                builder.ConfigureTestServices(services => OutboxBinding.AddHandlers(services, [handler, second]));
            });
        Host.Start();
    }

    [OneTimeTearDown]
    public async Task StopTheHost()
    {
        if (host is not null)
        {
            await host.DisposeAsync();
        }
    }

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        handler.Reset();
        second.Reset();
        acme = await Seed.CompanyAsync(Cancellation);
        globex = await Seed.CompanyAsync(Cancellation);
        subject = Ids.NewId();
    }

    [Test]
    public async Task Should_LeaveNoEvent_When_TheProducerNeverCommits()
    {
        await Outbox.RecordWithoutCommittingAsync(acme, Handled, "x");

        Assert.That(await Rows.RowsAsync(acme, Cancellation), Is.Empty, $"company {acme}: the event is part of the producer's work");
    }

    [Test]
    public async Task Should_LeaveNoEvent_When_TheProducersTransactionRollsBack()
    {
        await Outbox.RecordAndRollBackAsync(acme, Handled, "doomed", Cancellation);

        Assert.That(await Rows.RowsAsync(acme, Cancellation), Is.Empty, "no notice may survive work that did not happen");
    }

    [Test]
    public async Task Should_DeliverThePayloadAndMarkItSent_When_AHandlerClaimsTheEvent()
    {
        await Outbox.RecordAsync(acme, Handled, "hello", Cancellation);

        var delivered = await Outbox.DispatchAsync(acme, Cancellation);
        var row = await Rows.OnlyAsync(acme, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(delivered, Is.EqualTo(1));
            Assert.That(handler.Received, Has.Count.EqualTo(1));
            Assert.That(handler.Received[0].CompanyId, Is.EqualTo(acme));
            Assert.That(handler.Received[0].AggregateType, Is.EqualTo(OutboxFlow.AggregateType));
            Assert.That(handler.Received[0].AggregateId, Is.EqualTo(subject));
            Assert.That(handler.Received[0].Payload, Does.Contain("hello"));
            Assert.That(row.Status, Is.EqualTo("SENT"), $"row {row.Id}");
            Assert.That(row.Attempts, Is.EqualTo(1));
            Assert.That(row.LastError, Is.Null);
        });
    }

    [Test]
    public async Task Should_NotDeliverAgain_When_TheNextPassRuns()
    {
        await Outbox.RecordAsync(acme, Handled, "once", Cancellation);

        await Outbox.DispatchAsync(acme, Cancellation);
        var secondPass = await Outbox.DispatchAsync(acme, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(secondPass, Is.Zero);
            Assert.That(handler.Received, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_LeaveTheRowPendingWithTheError_When_TheHandlerFails()
    {
        handler.FailWith(new InvalidOperationException("the relay is down"));
        await Outbox.RecordAsync(acme, Handled, "retry me", Cancellation);

        var delivered = await Outbox.DispatchAsync(acme, Cancellation);
        var row = await Rows.OnlyAsync(acme, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(delivered, Is.Zero);
            Assert.That(row.Status, Is.EqualTo("PENDING"), "outbox_pending_idx is partial on PENDING: a retry parked elsewhere is lost");
            Assert.That(row.Attempts, Is.EqualTo(1));
            Assert.That(row.LastError, Does.Contain("InvalidOperationException").And.Contain("the relay is down"),
                "the type as well as the text");
        });
    }

    [Test]
    public async Task Should_StopAtFailed_When_TheAttemptCeilingIsReached()
    {
        handler.FailWith(new InvalidOperationException("still down"));
        await Outbox.RecordAsync(acme, Handled, "doomed", Cancellation);

        await Outbox.DispatchAsync(acme, Cancellation);
        await Outbox.DispatchAsync(acme, Cancellation);
        var row = await Rows.OnlyAsync(acme, Cancellation);
        var third = await Outbox.DispatchAsync(acme, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(row.Status, Is.EqualTo("FAILED"), "transient exhaustion is FAILED, replayable; DEAD means retrying cannot help");
            Assert.That(row.Attempts, Is.EqualTo(2));
            Assert.That(row.NextAttemptAt, Is.Null, "a terminal row must not stay on the due index");
            Assert.That(third, Is.Zero, "and it is not picked up again");
        });
    }

    [Test]
    public async Task Should_MarkItDead_When_NoHandlerClaimsTheType()
    {
        await Outbox.RecordAsync(acme, Unclaimed, "nobody wants this", Cancellation);

        var delivered = await Outbox.DispatchAsync(acme, Cancellation);
        var row = await Rows.OnlyAsync(acme, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(delivered, Is.Zero);
            Assert.That(row.Status, Is.EqualTo("DEAD"), "SENT would claim a delivery nothing made");
            Assert.That(row.LastError, Does.Contain(Unclaimed));
            Assert.That(row.NextAttemptAt, Is.Null);
        });
    }

    [Test]
    public async Task Should_DeliverOnlyTheOpenCompanysEvent_When_TwoCompaniesRecordTheSameEvent()
    {
        await Outbox.RecordAsync(acme, Handled, "identical", Cancellation);
        await Outbox.RecordAsync(globex, Handled, "identical", Cancellation);

        var delivered = await Outbox.DispatchAsync(acme, Cancellation);
        var globexRow = await Rows.OnlyAsync(globex, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(delivered, Is.EqualTo(1));
            Assert.That(handler.Received.Select(message => message.CompanyId), Is.EqualTo(new[] { acme }),
                "only Acme's — the payloads are identical, so a leak cannot pass as a match");
            Assert.That(globexRow.Status, Is.EqualTo("PENDING"), $"company {globex}'s event is untouched");
        });
    }

    [Test]
    public async Task Should_GiveTheSecondClaimNothing_When_TheRowIsLeased()
    {
        await Outbox.RecordAsync(acme, Handled, "leased", Cancellation);
        var entry = await Rows.OnlyAsync(acme, Cancellation);
        var now = Host.Time.GetUtcNow();

        var first = await Outbox.ClaimAsync(acme, entry.Id, now, Cancellation);
        var secondClaim = await Outbox.ClaimAsync(acme, entry.Id, now, Cancellation);
        var row = await Rows.OnlyAsync(acme, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.True);
            Assert.That(secondClaim, Is.False, "the lease is already held");
            Assert.That(row.Status, Is.EqualTo("PENDING"), "a SENDING status is one only a live process can leave");
            Assert.That(row.Attempts, Is.EqualTo(1));
            Assert.That(row.NextAttemptAt, Is.GreaterThan(now), "the lease ends in the future");
        });
    }

    [Test]
    public async Task Should_DeliverToEveryHandler_When_TwoHandlersClaimTheType()
    {
        await Outbox.RecordAsync(acme, Handled, "for both", Cancellation);

        await Outbox.DispatchAsync(acme, Cancellation);
        var row = await Rows.OnlyAsync(acme, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(handler.Received, Has.Count.EqualTo(1));
            Assert.That(second.Count, Is.EqualTo(1), "the fan-out is the feature; one handler winning by order is the defect");
            Assert.That(row.Status, Is.EqualTo("SENT"));
        });
    }

    [Test]
    public async Task Should_RecordOnce_When_ACoalescedEventIsAlreadyWaiting()
    {
        await Outbox.CoalesceAsync(acme, Handled, Cancellation);
        await Outbox.CoalesceAsync(acme, Handled, Cancellation);
        await Outbox.CoalesceAsync(acme, Handled, Cancellation);

        var rows = await Rows.RowsAsync(acme, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(rows, Has.Count.EqualTo(1), "two notices that a company's state moved are one notice");
            Assert.That(rows[0].AggregateId, Is.Null, "a coalesced event stands for every change, so it names none of them");
        });
    }

    [Test]
    public async Task Should_RecordASecondRow_When_TheWaitingCoalescedEventIsAlreadyClaimed()
    {
        await Outbox.CoalesceAsync(acme, Handled, Cancellation);
        var inFlight = await Rows.OnlyAsync(acme, Cancellation);
        await Outbox.ClaimAsync(acme, inFlight.Id, Host.Time.GetUtcNow(), Cancellation);

        await Outbox.CoalesceAsync(acme, Handled, Cancellation);

        Assert.That(await Rows.RowsAsync(acme, Cancellation), Has.Count.EqualTo(2),
            "a handler that already read cannot stand for a write committed afterwards");
    }

    [Test]
    public void Should_RefuseToDispatch_When_ATransactionIsOpen()
    {
        var refusal = Assert.ThrowsAsync<InvalidOperationException>(() => Outbox.DispatchInsideATransactionAsync(acme, Cancellation));

        Assert.That(refusal.Message, Does.Contain("must not run inside a transaction"), "claim, deliver and settle are three transactions; one around them collapses the lease");
    }
}
