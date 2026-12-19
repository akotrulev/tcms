namespace Tcms.Integration.Notifications;

public sealed record NotificationSubscriptionBody(string? EventType, int? MinFailures);
