using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Tcms.Auth.Oidc;

/// <summary>
/// The secrets an authorization-code flow mints and stores — <c>state</c>, <c>nonce</c>, the PKCE verifier — and their
/// derived forms. Shared by the SSO and social flows, which the Java wrote twice.
/// </summary>
internal static class FlowSecrets
{
    /// <summary>32 random bytes: base64url, 43 characters — inside RFC 7636's 43–128 for a verifier.</summary>
    private const int Bytes = 32;

    public static string NewToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(Bytes));

    /// <summary>S256, the only method sent: <c>plain</c> is PKCE with the proof removed.</summary>
    public static string ChallengeFor(string verifier) =>
        Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    /// <summary>How a <c>state</c> is stored and looked up — never as itself, so a database read yields nothing replayable.</summary>
    public static string Digest(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
