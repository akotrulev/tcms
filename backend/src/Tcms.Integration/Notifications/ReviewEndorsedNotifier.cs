using Tcms.Tenancy;

namespace Tcms.Integration.Notifications;

internal sealed class ReviewEndorsedNotifier(
    NotificationDispatcher dispatcher, INotificationProjects projects, ReviewSubjects subjects, ReviewNotices notices)
    : IOutboxHandler<ReviewVerdictPayload>
{
    public async Task HandleAsync(OutboxMessage message, ReviewVerdictPayload payload, CancellationToken cancellationToken) =>
        await dispatcher.DispatchAsync(
            payload.ProjectId,
            OutboxEvents.ReviewEndorsed,
            payload.EventId,
            null,
            NotificationTexts.ReviewEndorsed(
                payload,
                await projects.NameOfAsync(payload.ProjectId, cancellationToken),
                await subjects.DescribeAsync(payload.SubjectType, payload.ProjectId, payload.SubjectId, cancellationToken),
                await notices.NameOfAsync(payload.ReviewerId, cancellationToken),
                await notices.NameOfAsync(payload.SubmittedBy, cancellationToken)),
            cancellationToken);
}
