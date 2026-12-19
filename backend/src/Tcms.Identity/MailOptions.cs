namespace Tcms.Identity;

/// <summary>
/// <c>Tcms:Mail</c> — the SMTP relay (plan 026 D16). An absent or blank <see cref="Host"/> is a named state, not an error:
/// the unconfigured mailer, which issues the invitation, sends nothing, says so in the log and answers
/// <c>emailed: false</c> — as the Java did with <c>spring.mail.host</c> unset or empty.
/// </summary>
public sealed class MailOptions
{
    public const string SectionName = "Tcms:Mail";

    public string? Host { get; set; }

    public int Port { get; set; } = 25;

    /// <summary>Whether there is a relay at all: blank counts as absent, as compose writes an unset variable as "".</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);
}
