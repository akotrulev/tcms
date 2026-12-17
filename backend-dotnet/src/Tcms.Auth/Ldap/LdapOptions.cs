namespace Tcms.Auth.Ldap;

/// <summary>
/// Directory sign-in bounds — the Java <c>LdapProperties</c>, from <c>Tcms:Auth:Ldap</c>. The directory is the customer's,
/// on their network, and every bind against it is reachable by anyone who can post to the sign-in endpoint.
/// </summary>
public sealed class LdapOptions
{
    public const string SectionName = "Tcms:Auth:Ldap";

    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(3);

    public TimeSpan ReadTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Failed binds per (provider, address) before this instance stops asking. Below the customer's own lockout, so a
    /// stranger guessing passwords locks the guesser out here, never the employee at their directory.
    /// </summary>
    public int MaxBindAttempts { get; set; } = 5;

    public TimeSpan BindLockout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// A PEM file of the roots an <c>ldaps://</c> or StartTLS directory may chain to, besides the system's — a customer's
    /// directory is usually signed by the customer's own CA. Unset: the system trust store alone.
    /// </summary>
    public string? TrustedCaFile { get; set; }
}
