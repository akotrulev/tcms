using Microsoft.IdentityModel.JsonWebTokens;

namespace Tcms.Auth.Oidc;

/// <summary>The claims the flows read from a verified <c>id_token</c>, beyond its subject.</summary>
internal static class IdTokenClaims
{
    public static string? Text(JsonWebToken token, string claim)
    {
        ArgumentNullException.ThrowIfNull(token);
        return token.TryGetPayloadValue<string>(claim, out var value) ? value : null;
    }

    /// <summary>
    /// <c>email_verified</c> is a boolean in the specification and a string in more than one real issuer's tokens. Anything
    /// not recognisably true is false — the safe direction, since the claim's only effect is to permit linking.
    /// </summary>
    public static bool EmailVerified(JsonWebToken token)
    {
        ArgumentNullException.ThrowIfNull(token);
        if (token.TryGetPayloadValue<bool>("email_verified", out var flag))
        {
            return flag;
        }

        return token.TryGetPayloadValue<string>("email_verified", out var text)
               && string.Equals(text, "true", StringComparison.OrdinalIgnoreCase);
    }
}
