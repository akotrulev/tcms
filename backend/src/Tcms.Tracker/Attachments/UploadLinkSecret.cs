using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// The secret part of an upload link: 256 random bits as 43 base64url characters. Stored only as its digest, so it is found by
/// an index lookup on that digest: what a comparison's timing could tell is about a digest, which gives no way back to a secret.
/// </summary>
internal static class UploadLinkSecret
{
    private const int Bytes = 32;
    private const int Characters = 43;

    public static string Mint() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(Bytes));

    /// <summary>Whether a presented string could be one, so that anything else costs no query.</summary>
    public static bool IsShaped(string presented) => presented.Length == Characters && Base64Url.IsValid(presented);

    /// <summary>The lower-case hex SHA-256 of the secret, as <c>upload_link_lookup.token_hash</c> holds it.</summary>
    public static string Digest(string secret) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
