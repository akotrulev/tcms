namespace Tcms.Integration.Notifications;

/// <summary>
/// What a delivery reads and records, the Java <c>NotificationLedger</c>. A port so the dispatch rules are unit-tested without a
/// database; each call is its own transaction, so no lock is held across a send.
/// </summary>
internal interface INotificationLedger
{
    /// <summary>The project's enabled channels subscribed to the type whose threshold the failure count meets, by name.</summary>
    Task<IReadOnlyList<SubscribedChannel>> SubscribedAsync(
        Guid projectId, string eventType, int? failures, CancellationToken cancellationToken);

    /// <summary>The channel's decrypted configuration, or null when it has been deleted.</summary>
    Task<ChannelConfig?> ResolveAsync(Guid channelId, CancellationToken cancellationToken);

    /// <summary>Opens the occurrence's row for this channel; false when it was already sent.</summary>
    Task<bool> BeginAttemptAsync(Guid channelId, Guid eventId, string eventType, CancellationToken cancellationToken);

    Task SucceededAsync(Guid channelId, Guid eventId, CancellationToken cancellationToken);

    Task FailedAsync(Guid channelId, Guid eventId, string error, CancellationToken cancellationToken);
}
