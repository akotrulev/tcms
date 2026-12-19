namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The instance's social sign-in configuration under test (plan 026 Q2), in the Java property names' .NET form
/// (<c>tcms.auth.social.github.client-id</c> → <c>Tcms:Auth:Social:Github:ClientId</c>). Absent means off, as in the Java.
/// </summary>
/// <remarks>
/// The client values are the Java tests' literals (<c>gh-client</c>, <c>goog-client</c>): fake relying-party
/// registrations that only the doubles ever see. The Java gate starts compose with the same GitHub pair
/// (<c>TCMS_SOCIAL_GITHUB_CLIENT_ID</c>, <c>TCMS_SOCIAL_GITHUB_CLIENT_SECRET</c>; plan 026 D14).
/// </remarks>
public static class SocialSettings
{
    public const string GithubClientId = "gh-client";
    public const string GithubClientSecret = "gh-secret";
    public const string GoogleClientId = "goog-client";
    public const string GoogleClientSecret = "goog-secret";

    /// <summary>GitHub configured, GitLab and Google not: every host's, and the compose stack's at the Java gate.</summary>
    public static IReadOnlyList<(string Key, string Value)> GithubOnly { get; } =
    [
        ("Tcms:Auth:Social:Github:ClientId", GithubClientId),
        ("Tcms:Auth:Social:Github:ClientSecret", GithubClientSecret),
    ];

    /// <summary>
    /// GitHub reached at <paramref name="github"/> (token exchange and API alike) and Google configured with
    /// <paramref name="googleIssuer"/> as its issuer; GitLab deliberately not, so the unconfigured refusal has a subject.
    /// </summary>
    public static IReadOnlyList<(string Key, string Value)> GithubAndGoogle(Uri github, string googleIssuer)
    {
        ArgumentNullException.ThrowIfNull(github);
        var origin = github.ToString().TrimEnd('/');
        return
        [
            .. GithubOnly,
            ("Tcms:Auth:Social:Github:WebBaseUrl", origin),
            ("Tcms:Auth:Social:Github:ApiBaseUrl", origin),
            ("Tcms:Auth:Social:Google:ClientId", GoogleClientId),
            ("Tcms:Auth:Social:Google:ClientSecret", GoogleClientSecret),
            ("Tcms:Auth:Social:Google:Issuer", googleIssuer),
        ];
    }
}
