namespace Tcms.Identity.Persistence;

/// <summary>
/// One whole, validated edit of a provider — everything but its key and kind, which are set once.
/// <see cref="Directory"/>'s <c>Url</c> is unused (the edit's own <see cref="IssuerUri"/> is the URL either way).
/// </summary>
public sealed record ProviderEdit(
    string DisplayName,
    string IssuerUri,
    string? ClientId,
    byte[]? ClientSecretEncrypted,
    DirectorySettings Directory,
    bool JitProvisioning,
    bool AutoLinkVerifiedEmail,
    string? GroupClaim,
    bool Enabled);
