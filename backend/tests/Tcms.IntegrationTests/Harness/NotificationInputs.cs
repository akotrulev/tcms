using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The channel service's inputs, as the Java <c>NotificationChannelTest</c> wrote them.</summary>
public static class NotificationInputs
{
    /// <summary>A Slack webhook address whose last segment is the secret part. Never printed in an assertion message.</summary>
    public const string Webhook = "https://hooks.slack.com/services/T00000000/B00000000/AcMeSeCrEtTaIl";

    public const string WebhookTail = "AcMeSeCrEtTaIl";

    /// <summary>A Slack channel on <see cref="Webhook"/>, told when a run completes.</summary>
    public static NotificationChannelInput Slack(string name) =>
        Slack(name, Webhook, Subscription(NotificationEventType.Execution_run_completed, 0));

    /// <summary>The same channel under another name and with no secret — an edit form's whole payload.</summary>
    public static NotificationChannelInput Rename(string name) =>
        Slack(name, null, Subscription(NotificationEventType.Execution_run_completed, 0));

    /// <summary>A Slack channel; a null <paramref name="secret"/> is one not sent.</summary>
    public static NotificationChannelInput Slack(string name, string? secret, params NotificationSubscriptionInput[] subscriptions) =>
        new(true, NotificationChannelKind.SLACK, name, [], secret, subscriptions);

    /// <summary>An email channel to <paramref name="recipients"/>, subscribed to nothing.</summary>
    public static NotificationChannelInput Email(string name, params string[] recipients) =>
        new(true, NotificationChannelKind.EMAIL, name, recipients, null, []);

    public static NotificationSubscriptionInput Subscription(NotificationEventType eventType, int minFailures) => new(eventType, minFailures);
}
