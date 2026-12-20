namespace Tcms.Integration.Notifications;

/// <summary>
/// Some channels were not told, so the outbox row is retried. The message goes to <c>outbox.last_error</c> and names the channels
/// only; why each failed is on its <c>notification_delivery</c> row.
/// </summary>
internal sealed class NotificationDeliveryFailedException(string eventType, IReadOnlyList<string> channels)
    : Exception(
        $"{eventType} could not be delivered to {channels.Count} channel(s): {string.Join(", ", channels)}. "
        + "See notification_delivery for each one's redacted error.");
