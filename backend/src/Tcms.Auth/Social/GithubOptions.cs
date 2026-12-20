namespace Tcms.Auth.Social;

/// <summary>GitHub's OAuth app, and where its two hosts are — the second pair overridable so a test can stand in for both.</summary>
public sealed class GithubOptions
{
    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    /// <summary>
    /// The browser's authorize page. Its own key rather than <see cref="WebBaseUrl"/>'s: the browser leg is never faked
    /// (no test follows it), the back channel is.
    /// </summary>
    public Uri AuthorizeUrl { get; set; } = new("https://github.com/login/oauth/authorize");

    /// <summary>Where the code is exchanged: <c>{WebBaseUrl}/login/oauth/access_token</c>.</summary>
    public Uri WebBaseUrl { get; set; } = new("https://github.com");

    /// <summary>Where the person is read: <c>{ApiBaseUrl}/user</c> and <c>/user/emails</c>.</summary>
    public Uri ApiBaseUrl { get; set; } = new("https://api.github.com");

    public bool Configured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}
