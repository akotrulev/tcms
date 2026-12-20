namespace Tcms.Integration.Notifications;

/// <summary>A project's name as a notice gives it. A port for the database read, so a notifier is unit-tested without one.</summary>
internal interface INotificationProjects
{
    Task<string> NameOfAsync(Guid projectId, CancellationToken cancellationToken);
}
