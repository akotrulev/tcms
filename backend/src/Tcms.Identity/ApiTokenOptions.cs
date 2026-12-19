namespace Tcms.Identity;

/// <summary>
/// <c>Tcms:ApiToken</c> — the Java <c>ApiTokenProperties</c> (<c>tcms.api-token</c>).
/// </summary>
public sealed class ApiTokenOptions
{
    public const string SectionName = "Tcms:ApiToken";

    /// <summary>
    /// How stale <c>api_token.last_used_at</c> may be before an authenticated request is worth an <c>UPDATE</c>. Coarse on
    /// purpose: its only reader is an administrator deciding whether a credential is still in use. Zero is per request.
    /// </summary>
    public TimeSpan LastUsedResolution { get; set; } = TimeSpan.FromHours(1);
}
