namespace Tcms.Integration.Notifications;

/// <summary>
/// A channel as sent. Strings where the contract has enums, so an unknown kind or event is a field error. <see cref="ToString"/>
/// omits the secret.
/// </summary>
internal sealed record NotificationChannelBody(
    string? Kind,
    string? Name,
    bool? Enabled,
    IReadOnlyList<string>? Recipients,
    string? Secret,
    IReadOnlyList<NotificationSubscriptionBody>? Subscriptions)
{
    public override string ToString() => $"NotificationChannelBody {Kind}";
}
