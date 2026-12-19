using Tcms.Http.Contract;

namespace Tcms.Integration.Notifications;

/// <summary>The rules a channel write is held to, the Java <c>NotificationChannelService.validate</c>; every error at once.</summary>
internal static class NotificationChannelEdit
{
    /// <param name="body">The channel as sent. The kind of an update is checked and then ignored: a channel keeps its own.</param>
    /// <param name="creating">A webhook channel needs its URL only when it is created.</param>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Validate(NotificationChannelBody body, bool creating)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(body.Name))
        {
            errors["name"] = ["Give the channel a name."];
        }

        if (KindOf(body.Kind) is not { } kind)
        {
            errors["kind"] = ["Choose a kind: SLACK, TEAMS or EMAIL."];
        }
        else if (kind == NotificationChannelKind.EMAIL)
        {
            if (body.Recipients is not { Count: > 0 })
            {
                errors["recipients"] = ["Add at least one recipient."];
            }
        }
        else if (creating && string.IsNullOrWhiteSpace(body.Secret))
        {
            errors["secret"] = ["Paste the incoming webhook URL."];
        }

        if (SubscriptionError(body.Subscriptions ?? []) is { } refused)
        {
            errors["subscriptions"] = [refused];
        }

        return errors;
    }

    /// <summary>The kind by its wire name exactly; a number or another casing is no kind.</summary>
    public static NotificationChannelKind? KindOf(string? kind) =>
        kind is not null && Enum.IsDefined(typeof(NotificationChannelKind), kind) ? Enum.Parse<NotificationChannelKind>(kind) : null;

    private static string? SubscriptionError(IReadOnlyList<NotificationSubscriptionBody> subscriptions)
    {
        var unknown = subscriptions
            .Select(subscription => subscription?.EventType ?? "(none)")
            .Where(eventType => !NotificationEvents.Deliverable.Contains(eventType))
            .ToList();
        if (unknown.Count > 0)
        {
            return $"Not an event this instance sends: {string.Join(", ", unknown)}";
        }

        return subscriptions.DistinctBy(subscription => subscription.EventType).Count() < subscriptions.Count
            ? "Subscribe to each event once."
            : null;
    }
}
