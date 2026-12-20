using MailKit.Security;

namespace Tcms.Identity;

/// <summary>
/// <c>Tcms:Mail</c> — the SMTP relay (plan 026 D16). An absent or blank <see cref="Host"/> is a named state, not an error:
/// the unconfigured mailer, which issues the invitation, sends nothing, says so in the log and answers
/// <c>emailed: false</c> — as the Java did with <c>spring.mail.host</c> unset or empty.
/// </summary>
/// <remarks>
/// <see cref="Security"/> and the credentials are what a provider relay (Gmail, SES, Postmark) needs: STARTTLS, then AUTH.
/// ~~No TLS and no AUTH (plan 026 D37, 033 D52)~~ → superseded 2026-12-20: the lab's Gmail relay refused every message with
/// "530 Must issue a STARTTLS command first", and provisioning a company failed with it. The default stays <c>None</c> so a
/// local relay (compose, the integration suite's fake) keeps working unchanged; <c>deploy/compose.prod.yaml</c> sets
/// <c>StartTls</c>.
/// </remarks>
public sealed class MailOptions
{
    public const string SectionName = "Tcms:Mail";

    public string? Host { get; set; }

    public int Port { get; set; } = 25;

    /// <summary>
    /// How the connection is secured: <c>None</c>, <c>StartTls</c> (port 587, required — a relay that does not offer it is
    /// refused), <c>SslOnConnect</c> (port 465), <c>StartTlsWhenAvailable</c> or <c>Auto</c>.
    /// </summary>
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.None;

    /// <summary>The relay's login. Blank means no AUTH — compose writes an unset variable as "".</summary>
    public string? Username { get; set; }

    public string? Password { get; set; }

    /// <summary>Whether there is a relay at all: blank counts as absent, as compose writes an unset variable as "".</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);

    /// <summary>Whether to log in after connecting.</summary>
    public bool HasCredentials => !string.IsNullOrWhiteSpace(Username);
}
