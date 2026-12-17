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
    /// <summary>The <c>iss</c> both backends sign and require.</summary>
    public const string Issuer = "tcms";

    /// <summary>The <c>sub</c> and <c>co</c> claims of <paramref name="token"/>, read without checking its signature.</summary>
    public static (Guid UserId, Guid? CompanyId) SubjectOf(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        var payload = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        var padded = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        using var claims = JsonDocument.Parse(Convert.FromBase64String(padded));
        var company = claims.RootElement.TryGetProperty("co", out var co) && co.ValueKind == JsonValueKind.String ? co.GetGuid() : (Guid?)null;
        return (claims.RootElement.GetProperty("sub").GetGuid(), company);
    }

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
