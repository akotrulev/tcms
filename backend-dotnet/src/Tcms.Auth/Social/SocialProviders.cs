using Tcms.Identity;
using Tcms.Identity.Persistence;
using WireProvider = Tcms.Http.Contract.SocialProvider;

namespace Tcms.Auth.Social;

/// <summary>A provider's three spellings: the path segment, the stored name, and the contract's enum.</summary>
internal static class SocialProviders
{
    /// <summary>
    /// A path segment or a stored name, by name and case-insensitively — never <see cref="Enum.TryParse{TEnum}(string, out TEnum)"/>,
    /// which also accepts <c>"1"</c> and would make a number a provider.
    /// </summary>
    public static SocialProviderKey? Parse(string? name) =>
        Enum.GetValues<SocialProviderKey>()
            .Select(key => (SocialProviderKey?)key)
            .FirstOrDefault(key => string.Equals(key.ToString(), name, StringComparison.OrdinalIgnoreCase));

    public static string Stored(SocialProviderKey provider) => UserSocialIdentity.StoredName(provider);

    public static WireProvider Wire(SocialProviderKey provider) => provider switch
    {
        SocialProviderKey.Github => WireProvider.GITHUB,
        SocialProviderKey.Gitlab => WireProvider.GITLAB,
        SocialProviderKey.Google => WireProvider.GOOGLE,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, "Not a social provider."),
    };
}
