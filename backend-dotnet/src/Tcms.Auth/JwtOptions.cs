namespace Tcms.Auth;

/// <summary>
/// <c>Tcms:Auth:Jwt</c> — how session tokens are signed and how long they last (the Java <c>JwtProperties</c>).
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Tcms:Auth:Jwt";

    /// <summary>
    /// The HMAC signing key. <strong>Required, with no default</strong> (plan 026 D4): a defaulted signing key is a forged
    /// session for anyone who can read the repository. <see cref="JwtOptionsValidator"/> holds the bars.
    /// </summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>Stamped as <c>iss</c> and required on validation, so a token another system signed with a shared key is refused.</summary>
    public string Issuer { get; set; } = "tcms";

    /// <summary>
    /// A normal session. Hours, not minutes, because the token carries no grants: every request re-resolves permissions
    /// and the <c>pv</c> epoch revokes at once. When grant claims move into the token this comes down with them.
    /// </summary>
    public TimeSpan Ttl { get; set; } = TimeSpan.FromHours(8);

    /// <summary>A "remember me" session.</summary>
    public TimeSpan RememberMeTtl { get; set; } = TimeSpan.FromDays(30);

    public TimeSpan TtlFor(bool rememberMe) => rememberMe ? RememberMeTtl : Ttl;
}
