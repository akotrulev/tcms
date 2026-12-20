using System.Text.RegularExpressions;

namespace Tcms.Identity;

/// <summary>
/// The Java <c>IdentityProviderService.validate</c>: every refusal at once, keyed by the field the form lands it on. The
/// arm follows the submitted kind, as the Java's did. Two directory rules are security, not style: an unencrypted bind
/// puts the person's directory password on the wire, and a filter without <c>{0}</c> is injection on an anonymous surface.
/// </summary>
internal static partial class IdentityProviderValidation
{
    public const int MaxDisplayName = 120;
    public const int MaxKey = 60;
    public const int MaxUri = 500;

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Of(IdentityProviderBody body, bool registering)
    {
        ArgumentNullException.ThrowIfNull(body);
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (registering)
        {
            var key = Trimmed(body.Key);
            if (!KeyPattern().IsMatch(key) || key.Length > MaxKey)
            {
                errors["key"] = [$"A key is lowercase letters, digits and hyphens, up to {MaxKey} characters."];
            }

            if (body.Kind is null)
            {
                errors["kind"] = ["Choose what kind of provider this is."];
            }
        }

        var displayName = Trimmed(body.DisplayName);
        if (displayName.Length == 0 || displayName.Length > MaxDisplayName)
        {
            errors["displayName"] = [$"A display name is required, up to {MaxDisplayName} characters."];
        }

        if (body.IsDirectory)
        {
            Directory(body, errors);
        }
        else
        {
            Issuer(body, errors);
        }

        return errors;
    }

    /// <summary>
    /// The discovery document, and so every signing key a signature is checked against, is fetched from the issuer: over
    /// http, anyone on the path chooses the keys that decide who signs in.
    /// </summary>
    private static void Issuer(IdentityProviderBody body, Dictionary<string, IReadOnlyList<string>> errors)
    {
        var issuerUri = Trimmed(body.IssuerUri);
        if (!issuerUri.StartsWith("https://", StringComparison.Ordinal) || issuerUri.Length > MaxUri)
        {
            errors["issuerUri"] = ["The issuer must be an https:// URL."];
        }

        var clientId = Trimmed(body.ClientId);
        if (clientId.Length == 0 || clientId.Length > MaxUri)
        {
            errors["clientId"] = ["A client id is required."];
        }
    }

    private static void Directory(IdentityProviderBody body, Dictionary<string, IReadOnlyList<string>> errors)
    {
        var url = Trimmed(body.IssuerUri);
        if (!LdapUrl().IsMatch(url) || url.Length > MaxUri || (!LdapsUrl().IsMatch(url) && body.StartTls != true))
        {
            errors["issuerUri"] =
            [
                "A directory URL must be ldaps://, or ldap:// with StartTLS — a plain bind puts your people's directory "
                + "passwords on the wire.",
            ];
        }

        if (Trimmed(body.UserSearchBase).Length == 0)
        {
            errors["userSearchBase"] = ["A search base is required — 'ou=people,dc=acme,dc=test'."];
        }

        var filter = Trimmed(body.UserSearchFilter);
        if (filter.Length == 0 || !filter.Contains("{0}", StringComparison.Ordinal))
        {
            errors["userSearchFilter"] =
            [
                "A search filter is required and must contain {0}, where the address is substituted — "
                + "'(|(userPrincipalName={0})(mail={0}))'.",
            ];
        }

        if (Trimmed(body.UserIdAttribute).Length == 0)
        {
            errors["userIdAttribute"] =
            [
                "Name the attribute holding the directory's own identifier — 'objectGUID' on Active Directory, 'entryUUID' "
                + "on OpenLDAP. Not a DN: a DN changes when somebody moves between OUs.",
            ];
        }
    }

    public static string Trimmed(string? value) => value?.Trim() ?? string.Empty;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,58}[a-z0-9]$")]
    private static partial Regex KeyPattern();

    [GeneratedRegex("^ldaps?://.+")]
    private static partial Regex LdapUrl();

    [GeneratedRegex("^ldaps://.+")]
    private static partial Regex LdapsUrl();
}
