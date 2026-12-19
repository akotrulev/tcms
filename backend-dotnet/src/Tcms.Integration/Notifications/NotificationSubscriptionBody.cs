namespace Tcms.Integration.Notifications;

internal sealed record NotificationSubscriptionBody(string? EventType, int? MinFailures);
