namespace Tcms.Integration.Notifications;

/// <summary>Adding a notification channel. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface INotificationChannelService
{
    Task<NotificationChannelWrite> CreateAsync(Guid userId, Guid projectId, NotificationChannelBody body, CancellationToken cancellationToken);
}
