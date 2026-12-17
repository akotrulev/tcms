using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>Builds the <c>id_token</c>s an issuer would sign, over a key generated here — no issuer, network or JWKS.</summary>
internal sealed class IdTokens : IDisposable
{
    public const string Issuer = "https://idp.acme.test/realms/acme";
    public const string ClientId = "tcms";
    public const string Nonce = "the-attempts-nonce";

    private readonly RSA rsa = RSA.Create(2048);

    public IdTokens(string keyId = "k1")
    {
        Key = new RsaSecurityKey(rsa) { KeyId = keyId };
    }

    public static DateTimeOffset Now { get; } = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    public RsaSecurityKey Key { get; }

    public string Jwks
    {
        get
        {
            var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(Key);
            return $$"""{"keys":[{"kty":"RSA","use":"sig","alg":"RS256","kid":"{{jwk.Kid}}","n":"{{jwk.N}}","e":"{{jwk.E}}"}]}""";
        }
    }

    public string Mint(
        string? issuer = Issuer, string? audience = ClientId, string? nonce = Nonce, TimeSpan? expiresIn = null, TimeSpan? notBeforeIn = null,
        SigningCredentials? signing = null)
    {
        var claims = new Dictionary<string, object> { ["sub"] = "kim-at-acme", ["email"] = "kim@acme.test", ["email_verified"] = true };
        if (nonce is not null)
        {
            claims["nonce"] = nonce;
        }

        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            IssuedAt = Now.UtcDateTime,
            NotBefore = (Now + (notBeforeIn ?? TimeSpan.Zero)).UtcDateTime,
            Expires = (Now + (expiresIn ?? TimeSpan.FromMinutes(5))).UtcDateTime,
            SigningCredentials = signing ?? new SigningCredentials(Key, SecurityAlgorithms.RsaSha256),
        });
    }

    public void Dispose() => rsa.Dispose();
}
