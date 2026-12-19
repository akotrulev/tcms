namespace Tcms.Integration.Persistence;

/// <summary>The Java <c>NotificationSubscription</c>'s factory and its one rule.</summary>
public sealed partial class NotificationSubscription
{
    internal static NotificationSubscription Of(Guid id, Guid companyId, Guid channelId, string eventType, int minFailures) => new()
    {
        Id = id,
        CompanyId = companyId,
        ChannelId = channelId,
        EventType = eventType,
        MinFailures = minFailures,
    };

    /// <summary>The threshold is a predicate on the event: an event that counts no failures passes every threshold.</summary>
    internal bool Wants(int? failures) => failures is null || failures >= MinFailures;
}
