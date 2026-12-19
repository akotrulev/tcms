namespace Tcms.Auth.Sso;

/// <summary>What somebody typed on the sign-in form; only its domain is used.</summary>
internal sealed record ProviderDiscoveryBody(string? Email);
