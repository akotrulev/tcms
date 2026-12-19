namespace Tcms.Integration.Notifications;

/// <summary>
/// <c>Tcms:Integration:Mail</c> — the sender of an email channel's message, the Java <c>NotificationMailProperties</c>. The relay
/// is <c>Tcms:Mail</c>, the invitations' (plan 026 §5): there is no second one.
/// </summary>
internal sealed class NotificationMailOptions
{
    public const string SectionName = "Tcms:Integration:Mail";

    public string FromAddress { get; set; } = "tcms@localhost";
}
