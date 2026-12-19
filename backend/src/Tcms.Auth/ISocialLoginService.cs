using Tcms.Identity;

namespace Tcms.Auth;

/// <summary>
/// Social sign-in's orchestration: two intents (LOGIN, LINK), one callback, one refusal. The Java
/// <c>SocialLoginService</c>. Attempts live in <c>social_login_attempt</c>, keyed by the SHA-256 hex of the state,
/// and are claimed once. Called before any company is chosen.
/// </summary>
public interface ISocialLoginService
{
    /// <summary>The providers with a client id and secret, in the order the sign-in page offers them.</summary>
    IReadOnlyList<SocialProviderKey> ConfiguredProviders { get; }

    /// <summary>The provider's authorize URL for a LOGIN attempt; null when the provider is not configured.</summary>
    Task<string?> AuthorizeAsync(SocialProviderKey provider, CancellationToken cancellationToken);

    /// <summary>The provider's authorize URL for a LINK attempt bound to <paramref name="userId"/>; null when not configured.</summary>
    Task<string?> BeginLinkAsync(SocialProviderKey provider, Guid userId, CancellationToken cancellationToken);

    /// <summary>Completes the attempt <paramref name="state"/> names, exactly once.</summary>
    Task<SocialLoginOutcome> CallbackAsync(string? state, string? code, CancellationToken cancellationToken);

    /// <summary>The SPA landing for every refusal: one opaque marker in the fragment.</summary>
    string FailureUrl();

    /// <summary>The SPA landing after a LOGIN: the session in the fragment, never the query string.</summary>
    string LandingUrl(SocialSignedIn signedIn);

    /// <summary>The SPA landing after a LINK, naming the provider in the fragment.</summary>
    string LinkedUrl(SocialProviderKey provider);
}
