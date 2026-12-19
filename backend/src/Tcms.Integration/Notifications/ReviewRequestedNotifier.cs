using Tcms.Tenancy;

namespace Tcms.Integration.Notifications;

internal sealed class ReviewRequestedNotifier(
    NotificationDispatcher dispatcher, INotificationProjects projects, ReviewSubjects subjects, ReviewNotices notices)
    : IOutboxHandler<ReviewRequestedPayload>
{
    public async Task HandleAsync(OutboxMessage message, ReviewRequestedPayload payload, CancellationToken cancellationToken)
    {
        var askedOf = payload.AssigneeUserId is not null
            ? await notices.NameOfAsync(payload.AssigneeUserId, cancellationToken)
            : await notices.TeamNameOfAsync(payload.AssigneeTeamId, cancellationToken);
        await dispatcher.DispatchAsync(
            payload.ProjectId,
            OutboxEvents.ReviewRequested,
            payload.EventId,
            null,
            NotificationTexts.ReviewRequested(
                payload,
                await projects.NameOfAsync(payload.ProjectId, cancellationToken),
                await subjects.DescribeAsync(payload.SubjectType, payload.ProjectId, payload.SubjectId, cancellationToken),
                askedOf,
                await notices.NameOfAsync(payload.RequestedBy, cancellationToken)),
            cancellationToken);
    }
}
