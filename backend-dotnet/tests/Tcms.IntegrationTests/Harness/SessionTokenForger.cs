using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Signs an HS256 session token the way the server does (<c>iss</c>, <c>sub</c>, <c>iat</c>, <c>exp</c>, <c>jti</c>,
/// <c>pv</c>, <c>co</c> — the Java <c>SessionTokens</c>), with any key and any issuer: the token a test needs that is
/// valid in every respect but one.
/// </summary>
public static class SessionTokenForger
{
    public static string Sign(string signingKey, SessionClaims claims)
    {
        ArgumentNullException.ThrowIfNull(signingKey);
        ArgumentNullException.ThrowIfNull(claims);
        var header = Encode(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string> { ["alg"] = "HS256" }));
        var payload = Encode(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["iss"] = claims.Issuer,
            ["sub"] = claims.UserId.ToString("D"),
            ["iat"] = claims.IssuedAt.ToUnixTimeSeconds(),
            ["exp"] = claims.ExpiresAt.ToUnixTimeSeconds(),
            ["jti"] = claims.TokenId.ToString("D"),
            ["pv"] = claims.PermissionVersion,
            ["co"] = claims.CompanyId.ToString("D"),
        }));
        var signature = Encode(HMACSHA256.HashData(Encoding.UTF8.GetBytes(signingKey), Encoding.ASCII.GetBytes($"{header}.{payload}")));
        return $"{header}.{payload}.{signature}";
    }

    private static string Encode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
