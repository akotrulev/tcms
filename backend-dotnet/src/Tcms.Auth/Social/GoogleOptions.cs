namespace Tcms.Auth.Social;

/// <summary>Google's OAuth client and its OIDC issuer.</summary>
public sealed class GoogleOptions
{
    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    public Uri Issuer { get; set; } = new("https://accounts.google.com");

    public bool Configured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}
