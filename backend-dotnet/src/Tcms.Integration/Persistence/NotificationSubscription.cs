using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in NotificationSubscription.Behaviour.cs.
namespace Tcms.Integration.Persistence;

/// <summary>
/// One row per event type a channel wants. A channel with no rows here is configured and silent, which is a legitimate state and the one a channel is created in.
/// </summary>
public sealed partial class NotificationSubscription : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private NotificationSubscription()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ChannelId { get; private set; }

    /// <summary>
    /// The outbox event type, matched by string exactly as OutboxHandler matches it — execution.run_completed today. TEXT and not an enum: the vocabulary lives in Java (OutboxEvents) and a CHECK here would be a second copy of it that a migration has to move.
    /// </summary>
    public string EventType { get; private set; }

    /// <summary>
    /// How many failures a run must have before this subscription wants to hear about it. 0 is every run, and is the default. A predicate on the event rather than an event of its own, so that `execution` never learns what any subscriber considers alarming — see this migration&apos;s header. Meaningless for event types that carry no failure count, where it stays 0.
    /// </summary>
    public int MinFailures { get; private set; }
}
