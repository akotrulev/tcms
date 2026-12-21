using System.Security.Cryptography;
using System.Text;

namespace Tcms.Integration.GitHub;

/// <summary>
/// What <c>X-Hub-Signature-256</c> must say: <c>sha256=</c> and the lower-case hex HMAC-SHA256 of the raw body, keyed with the
/// connection's secret as shown. The header is compared as sent and in constant time, so upper-case hex is refused (test plan OQ22).
/// </summary>
internal static class GitHubSignature
{
    public const string Prefix = "sha256=";

    public static string Of(string secret, ReadOnlySpan<byte> body) =>
        Prefix + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body));

    public static bool IsValid(string secret, ReadOnlySpan<byte> body, string? header)
    {
        if (header is null || !header.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(header), Encoding.UTF8.GetBytes(Of(secret, body)));
    }
}
