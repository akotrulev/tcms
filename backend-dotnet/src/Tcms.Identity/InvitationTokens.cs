using System.Security.Cryptography;
using System.Text;

namespace Tcms.Identity;

/// <summary>
/// Mints and digests invitation secrets — the Java <c>InvitationTokens</c>, the one place either happens. 32 CSPRNG bytes,
/// base64url without padding (43 characters); the digest is bare hex SHA-256, unsalted on purpose: the secret has no
/// dictionary behind it, and a salted or slow digest could not be looked up by equality.
/// </summary>
internal static class InvitationTokens
{
    private const int SecretBytes = 32;

    /// <summary>A fresh secret and its digest, as one value: neither can be stored or delivered without the other.</summary>
    public static InvitationToken Generate()
    {
        var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretBytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        return new InvitationToken(secret, Hash(secret));
    }

    /// <summary>The lookup key for a presented secret.</summary>
    public static string Hash(string secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
    }
}
