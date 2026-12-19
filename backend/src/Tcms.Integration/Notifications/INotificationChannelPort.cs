using Tcms.Http.Contract;

namespace Tcms.Integration.Notifications;

/// <summary>One transport — the Java <c>NotificationChannelPort</c>. Three adapters, chosen by the channel's kind.</summary>
internal interface INotificationChannelPort
{
    NotificationChannelKind Kind { get; }

    /// <summary>Sends once: no retry here, the outbox retries (plan 029 D2). Any failure is thrown.</summary>
    Task DeliverAsync(RenderedNotification notification, ChannelConfig config, CancellationToken cancellationToken);
}
