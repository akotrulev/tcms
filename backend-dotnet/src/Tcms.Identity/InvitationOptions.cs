namespace Tcms.Identity;

/// <summary>
/// <c>Tcms:Invitation</c> — the Java <c>InvitationProperties</c>: how an invitation is addressed and how long it lasts
/// (plan 026 D16). The link is <c>&lt;BaseUrl&gt;&lt;AcceptPath&gt;?token=&lt;secret&gt;</c>; the base URL is the SPA's public
/// origin, never derived from a request, because the provisioning verb has none and behind the proxy the container only
/// ever sees itself.
/// </summary>
public sealed class InvitationOptions
{
    public const string SectionName = "Tcms:Invitation";

    /// <summary>The SPA's public origin — the Java's local default, as <c>Tcms:Auth:Oidc</c>'s SPA origin reads it.</summary>
    public Uri BaseUrl { get; set; } = new("http://localhost:5173");

    public string AcceptPath { get; set; } = "/accept-invitation";

    /// <summary>Long enough to survive a weekend and a spam folder; short enough that a forwarded mail is no standing key.</summary>
    public TimeSpan Validity { get; set; } = TimeSpan.FromDays(7);

    /// <summary>The envelope sender of the invitation mail.</summary>
    public string FromAddress { get; set; } = "tcms@localhost";

    /// <summary>The activation link for <paramref name="secret"/>: the one place a live token legitimately travels.</summary>
    public string AcceptUrl(string secret) => $"{BaseUrl.ToString().TrimEnd('/')}{AcceptPath}?token={secret}";
}
