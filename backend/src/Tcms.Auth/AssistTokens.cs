using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;

namespace Tcms.Auth;

/// <summary>
/// Mints and verifies the assistant credential (plan 039): HS256 like a session, told apart by its <c>typ</c> header,
/// <c>at+assist</c>. It carries <c>sub</c>, <c>co</c> and <c>tid</c>, the <c>api_token</c> row that bounds it; what it may do is
/// read from that row and the evaluator on every request, never from the claims.
/// </summary>
/// <remarks>No clock skew: this instance issues and verifies it, and fifteen minutes means fifteen.</remarks>
internal sealed class AssistTokens(IOptions<JwtOptions> options, TimeProvider time, IIdGenerator ids) : IAssistantCredentials
{
    public const string Type = "at+assist";

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private const string TokenIdClaim = "tid";

    private readonly JwtOptions jwt = options.Value;

    private readonly JsonWebTokenHandler handler = new() { SetDefaultTimesOnTokenCreation = false };

    private SymmetricSecurityKey Key => new(Encoding.UTF8.GetBytes(jwt.Secret));

    public AssistantCredential Issue(Guid userId, Guid companyId, Guid tokenId)
    {
        var issuedAt = DateTimeOffset.FromUnixTimeSeconds(time.GetUtcNow().ToUnixTimeSeconds());
        var expiresAt = issuedAt + Lifetime;
        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            TokenType = Type,
            Issuer = jwt.Issuer,
            IssuedAt = issuedAt.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [JwtRegisteredClaimNames.Sub] = userId.ToString("D"),
                [JwtRegisteredClaimNames.Jti] = ids.NewId().ToString("D"),
                [TcmsClaims.Company] = companyId.ToString("D"),
                [TokenIdClaim] = tokenId.ToString("D"),
            },
            SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256),
        });
        return new AssistantCredential(expiresAt, token);
    }

    /// <summary>Whether <paramref name="bearer"/> says it is one, from its unverified header: which handler to ask.</summary>
    public bool Claims(string? bearer)
    {
        if (bearer is null || !handler.CanReadToken(bearer))
        {
            return false;
        }

        try
        {
            return string.Equals(handler.ReadJsonWebToken(bearer).Typ, Type, StringComparison.Ordinal);
        }
        catch (Exception unreadable) when (unreadable is ArgumentException or SecurityTokenException)
        {
            return false;
        }
    }

    /// <summary>The claims of <paramref name="token"/>, or null for any reason it is not this instance's live credential.</summary>
    public async Task<AssistClaims?> VerifyAsync(string token)
    {
        var result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidTypes = [Type],
            ValidIssuer = jwt.Issuer,
            ValidateIssuer = true,
            ValidateAudience = false,
            ValidateLifetime = false,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            IssuerSigningKey = Key,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        });
        return result.IsValid && result.SecurityToken is JsonWebToken verified
               && verified.ValidTo != DateTime.MinValue
               && time.GetUtcNow() < new DateTimeOffset(verified.ValidTo, TimeSpan.Zero)
               && Guid.TryParse(verified.Subject, out var userId)
               && verified.TryGetPayloadValue<string>(TcmsClaims.Company, out var company)
               && Guid.TryParse(company, out var companyId)
               && verified.TryGetPayloadValue<string>(TokenIdClaim, out var tid)
               && Guid.TryParse(tid, out var tokenId)
            ? new AssistClaims(userId, companyId, tokenId)
            : null;
    }
}
