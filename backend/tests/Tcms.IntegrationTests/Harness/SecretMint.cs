using System.Security.Cryptography;
using System.Text;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Mints credentials in the shapes the server stores them, for the rows a test seeds directly: an API token
/// (<c>tcms_</c> + 32 random bytes base64url, the Java <c>ApiTokenSecrets</c>) and an invitation token (32 random
/// bytes base64url, the Java <c>InvitationTokens</c>). Both are stored as bare lower-case hex SHA-256, so the
/// server can find them by digest.
/// </summary>
public static class SecretMint
{
    public const string ApiTokenPrefix = "tcms_";

    /// <summary>The Java <c>ApiToken.PREFIX_LENGTH</c>.</summary>
    private const int ListedPrefixLength = 12;

    public static MintedSecret ApiToken() => Of(ApiTokenPrefix + RandomBase64Url());

    public static MintedSecret Invitation() => Of(RandomBase64Url());

    /// <summary>The digest the server looks <paramref name="secret"/> up by.</summary>
    public static string HashOf(string secret) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    private static MintedSecret Of(string secret) => new(secret, HashOf(secret), secret[..ListedPrefixLength]);

    private static string RandomBase64Url() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
