using Tcms.Identity.Persistence;

namespace Tcms.Identity.UnitTests.Federation;

/// <summary>Provider rows as an administrator would leave them, built through the entity's own factories.</summary>
internal static class Providers
{
    public static readonly Guid Company = Guid.Parse("01a281a4-0000-7000-8000-00000000c0de");
    public static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    public static IdentityProvider Issuer(bool jit = false, bool autoLink = false, byte[]? secret = null)
    {
        var provider = IdentityProvider.RegisterIssuer(
            Guid.Parse("01a281a4-0000-7000-8000-0000000000a1"), Company, "acme-sso", "Acme SSO", "https://idp.acme.test", "tcms", secret, Guid.Empty, Now);
        provider.ApplyEdit(
            new ProviderEdit("Acme SSO", "https://idp.acme.test", "tcms", null, NoDirectory, jit, autoLink, null, Enabled: true), Guid.Empty, Now);
        return provider;
    }

    public static DirectorySettings NoDirectory { get; } = new("", null, null, false, null, null, null, null, null);
}
