using Tcms.Tenancy;

namespace Tcms.Integration.Notifications;

internal sealed class ItemAssignedNotifier(NotificationDispatcher dispatcher, INotificationProjects projects, ReviewNotices notices)
    : IOutboxHandler<ItemAssignedPayload>
{
    public async Task HandleAsync(OutboxMessage message, ItemAssignedPayload payload, CancellationToken cancellationToken) =>
        await dispatcher.DispatchAsync(
            payload.ProjectId,
            OutboxEvents.ItemAssigned,
            payload.EventId,
            null,
            NotificationTexts.ItemAssigned(
                payload,
                await projects.NameOfAsync(payload.ProjectId, cancellationToken),
                await notices.NameOfAsync(payload.AssigneeId, cancellationToken)),
            cancellationToken);
}
