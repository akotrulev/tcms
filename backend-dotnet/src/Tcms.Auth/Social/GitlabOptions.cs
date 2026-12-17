namespace Tcms.Auth.Social;

/// <summary>GitLab's OAuth app. <see cref="BaseUrl"/> is its OIDC issuer — gitlab.com, or a customer's self-managed one.</summary>
public sealed class GitlabOptions
{
    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    public Uri BaseUrl { get; set; } = new("https://gitlab.com");

    public bool Configured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}
