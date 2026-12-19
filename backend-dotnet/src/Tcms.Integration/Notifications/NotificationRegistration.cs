using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MimeKit;
using Tcms.Tenancy;

namespace Tcms.Integration.Notifications;

/// <summary>The notification half of <c>AddTcmsIntegration</c>: the channels, the ledger, the three adapters and the six notifiers.</summary>
internal static class NotificationRegistration
{
    public static void AddNotifications(this IServiceCollection services)
    {
        services.AddOptions<NotificationMailOptions>()
            .BindConfiguration(NotificationMailOptions.SectionName)
            .Validate(
                options => MailboxAddress.TryParse(options.FromAddress, out _),
                $"{NotificationMailOptions.SectionName}:FromAddress must be an email address.")
            .ValidateOnStart();
        services.AddScoped<NotificationChannelService>();
        services.AddScoped<INotificationChannelService>(provider => provider.GetRequiredService<NotificationChannelService>());
        services.AddScoped<INotificationLedger, NotificationLedger>();
        services.AddScoped<INotificationProjects, NotificationProjects>();
        services.AddScoped<ReviewSubjects>();
        services.AddScoped<ReviewNotices>();
        services.AddScoped<NotificationDispatcher>();
        services.AddScoped<WebhookPoster>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<INotificationChannelPort, SlackWebhookAdapter>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<INotificationChannelPort, TeamsWebhookAdapter>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<INotificationChannelPort, EmailNotificationAdapter>());
        AddNotifiers(services);
    }

    private static void AddNotifiers(IServiceCollection services)
    {
        services.AddOutboxHandler<RunCompletedPayload, RunCompletedNotifier>(OutboxEvents.RunCompleted);
        services.AddOutboxHandler<ItemAssignedPayload, ItemAssignedNotifier>(OutboxEvents.ItemAssigned);
        services.AddOutboxHandler<ReviewRequestedPayload, ReviewRequestedNotifier>(OutboxEvents.ReviewRequested);
        services.AddOutboxHandler<ReviewVerdictPayload, ReviewEndorsedNotifier>(OutboxEvents.ReviewEndorsed);
        services.AddOutboxHandler<ReviewVerdictPayload, ReviewChangesRequestedNotifier>(OutboxEvents.ReviewChangesRequested);
        services.AddOutboxHandler<ReviewApprovedPayload, ReviewApprovedNotifier>(OutboxEvents.ReviewApproved);
    }
}
