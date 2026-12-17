namespace Tcms.Identity.Persistence;

/// <summary>
/// The Java <c>ApiTokenLookup.of</c>: the unpoliced digest → (token, company) row the pre-authentication lookup reads with
/// no company set. Written only by <see cref="ApiToken.Issue"/>, beside the token it resolves.
/// </summary>
public sealed partial class ApiTokenLookup
{
    internal static ApiTokenLookup Of(string tokenHash, Guid tokenId, Guid companyId) =>
        new()
        {
            TokenHash = tokenHash,
            TokenId = tokenId,
            CompanyId = companyId,
        };
}
