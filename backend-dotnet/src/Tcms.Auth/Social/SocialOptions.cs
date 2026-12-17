using Tcms.Identity;

namespace Tcms.Auth.Social;

/// <summary>
/// Sign in with GitHub, GitLab or Google — the Java <c>SocialProperties</c>, from <c>Tcms:Auth:Social</c>. A provider with
/// both a client id and a secret is offered; any other is off, and the endpoints answer as if it did not exist.
/// </summary>
public sealed class SocialOptions
{
    public const string SectionName = "Tcms:Auth:Social";

    public GithubOptions Github { get; set; } = new();

    public GitlabOptions Gitlab { get; set; } = new();

    public GoogleOptions Google { get; set; } = new();

    /// <summary>In the order the sign-in page offers them.</summary>
    public IReadOnlyList<SocialProviderKey> ConfiguredProviders =>
        [.. Enum.GetValues<SocialProviderKey>().Where(Configured)];

    public bool Configured(SocialProviderKey provider) => provider switch
    {
        SocialProviderKey.Github => Github.Configured,
        SocialProviderKey.Gitlab => Gitlab.Configured,
        SocialProviderKey.Google => Google.Configured,
        _ => false,
    };

    /// <summary>The client id and secret, or null for an unconfigured provider.</summary>
    public (string ClientId, string ClientSecret)? ClientFor(SocialProviderKey provider) => provider switch
    {
        SocialProviderKey.Github when Github is { Configured: true, ClientId: { } id, ClientSecret: { } secret } => (id, secret),
        SocialProviderKey.Gitlab when Gitlab is { Configured: true, ClientId: { } id, ClientSecret: { } secret } => (id, secret),
        SocialProviderKey.Google when Google is { Configured: true, ClientId: { } id, ClientSecret: { } secret } => (id, secret),
        _ => null,
    };

    /// <summary>An OIDC provider's issuer, without a trailing slash; null for GitHub, which is not one.</summary>
    public string? IssuerOf(SocialProviderKey provider) => provider switch
    {
        SocialProviderKey.Gitlab => Origin(Gitlab.BaseUrl),
        SocialProviderKey.Google => Origin(Google.Issuer),
        _ => null,
    };

    private static string Origin(Uri uri) => uri.ToString().TrimEnd('/');
}
