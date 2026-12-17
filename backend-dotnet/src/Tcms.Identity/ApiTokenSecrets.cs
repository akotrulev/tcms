using System.Security.Cryptography;
using System.Text;

namespace Tcms.Identity;

/// <summary>
/// The presentation and digest of an API-token secret — the Java <c>ApiTokenSecrets</c>. The digest is bare hex SHA-256,
/// not a password hash: the secret comes from a CSPRNG, has no dictionary behind it, and a salted hash could not be
/// looked up by. Minting a secret arrives with issuing one (B6).
/// </summary>
public static class ApiTokenSecrets
{
    /// <summary>What every secret starts with, so a scanner can recognise a leaked one without knowing this instance.</summary>
    public const string Prefix = "tcms_";

    /// <summary>The <c>api_token_lookup.token_hash</c> of a presented secret.</summary>
    public static string Hash(string secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
    }

    /// <summary>
    /// Whether a presented string is shaped like one of ours — checked before the digest, so a session JWT is never hashed
    /// and looked up. A cheap filter, never a security boundary: the lookup is.
    /// </summary>
    public static bool LooksLikeApiToken(string? presented) =>
        presented is not null && presented.StartsWith(Prefix, StringComparison.Ordinal);
}
