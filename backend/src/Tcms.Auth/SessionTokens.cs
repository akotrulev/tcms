using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Tcms.Http;

namespace Tcms.Auth;

/// <summary>
/// Mints and verifies session tokens — the Java <c>SessionTokens</c> and <c>JwtConfiguration</c>. The only place a claim
/// set is assembled: <c>iss</c>, <c>sub</c>, <c>co</c> (absent for an account with no ACTIVE membership), <c>pv</c> (the
/// revocation epoch), <c>iat</c>, <c>exp</c>, <c>jti</c>. No grant claims: a second authorization path beside the evaluator
/// is the bug class the design exists to prevent.
/// </summary>
/// <remarks>
/// HS256 with the configured secret (its UTF-8 bytes, as the Java signed): one deployable issues and verifies its own
/// tokens, so there is no second party needing a public key. Verification checks the signature, the algorithm, the
/// issuer — a token another system signed with a leaked or shared key is refused — and expiry against the host clock,
/// with the Java decoder's one minute of skew. An assistant credential (<see cref="AssistTokens"/>), signed with the same
/// key, is refused by its type.
/// </remarks>
internal sealed class SessionTokens(IOptions<JwtOptions> options, TimeProvider time, IIdGenerator ids)
{
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(1);

    private readonly JwtOptions jwt = options.Value;

    private readonly JsonWebTokenHandler handler = new() { SetDefaultTimesOnTokenCreation = false };

    private SymmetricSecurityKey Key => new(Encoding.UTF8.GetBytes(jwt.Secret));

    /// <param name="companyId">The session's active company, or null for an account with no ACTIVE membership — such a
    /// session runs in the instance scope and holds SYSTEM permissions only.</param>
    public Session Issue(Guid userId, Guid? companyId, int permissionVersion, bool rememberMe)
    {
        var now = time.GetUtcNow();
        var expiresAt = now + jwt.TtlFor(rememberMe);
        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [JwtRegisteredClaimNames.Sub] = userId.ToString("D"),
            [JwtRegisteredClaimNames.Jti] = ids.NewId().ToString("D"),
            [TcmsClaims.PermissionVersion] = permissionVersion,
        };
        if (companyId is { } company)
        {
            claims[TcmsClaims.Company] = company.ToString("D");
        }

        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            IssuedAt = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256),
        });
        return new Session(token, expiresAt);
    }

    /// <summary>The claims of <paramref name="token"/>, or null for any reason it is not this instance's live session.</summary>
    public async Task<SessionClaims?> VerifyAsync(string token)
    {
        var result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidateIssuer = true,
            ValidateAudience = false,
            ValidateLifetime = false,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            IssuerSigningKey = Key,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        });
        if (!result.IsValid || result.SecurityToken is not JsonWebToken verified
            || string.Equals(verified.Typ, AssistTokens.Type, StringComparison.Ordinal)
            || verified.ValidTo == DateTime.MinValue
            || time.GetUtcNow() >= new DateTimeOffset(verified.ValidTo, TimeSpan.Zero) + ClockSkew
            || !Guid.TryParse(verified.Subject, out var userId)
            || !verified.TryGetPayloadValue<int>(TcmsClaims.PermissionVersion, out var permissionVersion))
        {
            return null;
        }

        if (!verified.TryGetPayloadValue<string>(TcmsClaims.Company, out var co))
        {
            return new SessionClaims(userId, null, permissionVersion);
        }

        return Guid.TryParse(co, out var companyId) ? new SessionClaims(userId, companyId, permissionVersion) : null;
    }
}
