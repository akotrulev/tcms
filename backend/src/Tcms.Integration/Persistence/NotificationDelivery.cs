using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in NotificationDelivery.Behaviour.cs.
namespace Tcms.Integration.Persistence;

/// <summary>
/// What was attempted, to which channel, and what came back — the operator-facing half, and the reason the feature is debuggable at all. It is ALSO the idempotency record: outbox delivery is at least once, so a handler that already posted has to be able to tell, and (company_id, channel_id, event_id) is the key it tells by.
/// </summary>
public sealed partial class NotificationDelivery : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private NotificationDelivery()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ChannelId { get; private set; }

    /// <summary>
    /// The occurrence, minted by the producer and carried in the outbox payload. Not the outbox row&apos;s id: a handler is deliberately given no row identity, so that it cannot mutate the delivery state of the row being delivered from inside the delivery.
    /// </summary>
    public Guid EventId { get; private set; }

    public string EventType { get; private set; }

    /// <summary>
    /// SENT or FAILED. A row exists as soon as an attempt is made, so a channel that has never been reachable is visible here rather than absent — an empty history and a broken webhook must not look the same.
    /// </summary>
    public string Status { get; private set; }

    /// <summary>
    /// How many times THIS channel has been tried for THIS occurrence. The outbox&apos;s own attempt count covers the whole event across every channel, and a fan-out of three where one webhook is dead makes those two numbers different — this is the one an operator is asking about.
    /// </summary>
    public int Attempt { get; private set; }

    /// <summary>
    /// The failure, REDACTED. A failed POST&apos;s message routinely quotes the URL it was posted to, and that URL is the credential — so this column is exactly where a webhook secret leaks into something an operator browses and a backup copies. Redaction has its own test, because a leak here is invisible in every green run.
    /// </summary>
    public string? Error { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }
}
