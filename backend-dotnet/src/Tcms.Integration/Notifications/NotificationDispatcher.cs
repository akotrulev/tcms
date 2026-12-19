using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;

namespace Tcms.Integration.Notifications;

/// <summary>
/// Tells every subscribed channel of one occurrence — the Java <c>NotificationDispatchService</c>. One channel's failure does not
/// stop the others; any failure fails the attempt, and the retry skips the channels already <c>SENT</c>.
/// </summary>
internal sealed partial class NotificationDispatcher(
    INotificationLedger ledger,
    IEnumerable<INotificationChannelPort> ports,
    ICompanyContext companyContext,
    ILogger<NotificationDispatcher> logger)
{
    private readonly Dictionary<NotificationChannelKind, INotificationChannelPort> byKind = ports.ToDictionary(port => port.Kind);

    /// <param name="failures">The occurrence's failure count, or null for one that has none.</param>
    /// <exception cref="NotificationDeliveryFailedException">At least one channel was not told.</exception>
    public async Task DispatchAsync(
        Guid projectId,
        string eventType,
        Guid eventId,
        int? failures,
        RenderedNotification notification,
        CancellationToken cancellationToken)
    {
        var failed = new List<string>();
        foreach (var channel in await ledger.SubscribedAsync(projectId, eventType, failures, cancellationToken))
        {
            if (await ledger.BeginAttemptAsync(channel.Id, eventId, eventType, cancellationToken)
                && !await DeliverAsync(projectId, channel, eventType, eventId, notification, cancellationToken))
            {
                failed.Add(channel.Name);
            }
        }

        if (failed.Count > 0)
        {
            throw new NotificationDeliveryFailedException(eventType, failed);
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A transport's failure is data: it is recorded on the delivery row and the other channels are still told. Shutdown is rethrown first.")]
    private async Task<bool> DeliverAsync(
        Guid projectId,
        SubscribedChannel channel,
        string eventType,
        Guid eventId,
        RenderedNotification notification,
        CancellationToken cancellationToken)
    {
        var kind = Enum.Parse<NotificationChannelKind>(channel.Kind);
        using var activity = IntegrationTelemetry.Source.StartActivity(IntegrationTelemetry.NotificationDeliverSpan);
        activity?.SetTag(IntegrationTelemetry.ChannelKindTag, KindName(kind));
        activity?.SetTag(IntegrationTelemetry.EventTypeTag, eventType);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        string? secret = null;
        try
        {
            var config = await ledger.ResolveAsync(channel.Id, cancellationToken)
                ?? throw new InvalidOperationException("The channel was deleted before it could be told");
            secret = config.WebhookUrl;
            await byKind[config.Kind].DeliverAsync(notification, config, cancellationToken);
            await ledger.SucceededAsync(channel.Id, eventId, cancellationToken);
            Count(kind, eventType, "sent");
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            var type = failure.GetType().Name;
            activity?.SetStatus(ActivityStatusCode.Error, type);
            await ledger.FailedAsync(
                channel.Id, eventId, SecretRedaction.Apply($"{type}: {failure.Message}", secret), cancellationToken);
            Count(kind, eventType, "failed");
            LogDeliveryFailed(channel.Id, eventType, type);
            return false;
        }
    }

    private static void Count(NotificationChannelKind kind, string eventType, string outcome) =>
        IntegrationTelemetry.NotificationDeliveries.Add(
            1,
            new TagList
            {
                { IntegrationTelemetry.ChannelKindTag, KindName(kind) },
                { IntegrationTelemetry.EventTypeTag, eventType },
                { IntegrationTelemetry.OutcomeTag, outcome },
            });

    private static string KindName(NotificationChannelKind kind) => kind switch
    {
        NotificationChannelKind.SLACK => "slack",
        NotificationChannelKind.TEAMS => "teams",
        _ => "email",
    };

    /// <summary>The type and not the message: a relay's refusal can name a recipient, and the row has the whole text.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message =
        "Notification delivery to channel {ChannelId} for {EventType} failed ({Failure}); notification_delivery.error says why")]
    private partial void LogDeliveryFailed(Guid channelId, string eventType, string failure);
}
