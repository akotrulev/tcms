namespace Tcms.Integration.Persistence;

/// <summary>
/// The Java <c>NotificationDelivery</c>'s factory. One row per channel and occurrence: a redelivery counts another attempt on it
/// (<c>NotificationLedger</c> settles it in one statement), never a second row.
/// </summary>
public sealed partial class NotificationDelivery
{
    internal const string Sent = "SENT";

    internal const string Failed = "FAILED";

    internal const int MaxErrorLength = 1000;

    /// <summary>Failed with no attempt until one is recorded, so a process that dies mid-send never reads as sent.</summary>
    internal static NotificationDelivery FirstAttempt(
        Guid id, Guid companyId, Guid channelId, Guid eventId, string eventType, DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            ChannelId = channelId,
            EventId = eventId,
            EventType = eventType,
            Status = Failed,
            Attempt = 0,
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        };

    internal static string Truncate(string error) => error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
}
