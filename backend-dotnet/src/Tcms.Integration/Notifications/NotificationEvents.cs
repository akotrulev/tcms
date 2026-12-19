using Tcms.Tenancy;

namespace Tcms.Integration.Notifications;

/// <summary>What a channel may subscribe to: exactly the events a notifier here handles, and the contract's <c>NotificationEventType</c>.</summary>
internal static class NotificationEvents
{
    public static readonly IReadOnlySet<string> Deliverable = new HashSet<string>(StringComparer.Ordinal)
    {
        OutboxEvents.RunCompleted,
        OutboxEvents.ItemAssigned,
        OutboxEvents.ReviewRequested,
        OutboxEvents.ReviewEndorsed,
        OutboxEvents.ReviewChangesRequested,
        OutboxEvents.ReviewApproved,
    };
}
