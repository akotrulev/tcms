using Tcms.Tenancy;

namespace Tcms.Integration.Notifications;

/// <summary>The only notice with a threshold: a channel may ask to hear of runs with failures only.</summary>
internal sealed class RunCompletedNotifier(NotificationDispatcher dispatcher, INotificationProjects projects)
    : IOutboxHandler<RunCompletedPayload>
{
    public async Task HandleAsync(OutboxMessage message, RunCompletedPayload payload, CancellationToken cancellationToken) =>
        await dispatcher.DispatchAsync(
            payload.ProjectId,
            OutboxEvents.RunCompleted,
            payload.EventId,
            payload.Failed,
            NotificationTexts.RunCompleted(payload, await projects.NameOfAsync(payload.ProjectId, cancellationToken)),
            cancellationToken);
}
