using Tcms.Tenancy;

namespace Tcms.Integration.Notifications;

internal sealed class ReviewApprovedNotifier(
    NotificationDispatcher dispatcher, INotificationProjects projects, ReviewSubjects subjects, ReviewNotices notices)
    : IOutboxHandler<ReviewApprovedPayload>
{
    public async Task HandleAsync(OutboxMessage message, ReviewApprovedPayload payload, CancellationToken cancellationToken) =>
        await dispatcher.DispatchAsync(
            payload.ProjectId,
            OutboxEvents.ReviewApproved,
            payload.EventId,
            null,
            NotificationTexts.ReviewApproved(
                payload,
                await projects.NameOfAsync(payload.ProjectId, cancellationToken),
                await subjects.DescribeAsync(payload.SubjectType, payload.ProjectId, payload.SubjectId, cancellationToken),
                await notices.NameOfAsync(payload.ApprovedBy, cancellationToken),
                await notices.NameOfAsync(payload.SubmittedBy, cancellationToken)),
            cancellationToken);
}
