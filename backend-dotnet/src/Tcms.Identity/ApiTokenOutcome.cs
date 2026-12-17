using IssuedApiTokenView = Tcms.Http.Contract.IssuedApiToken;
using TokenView = Tcms.Http.Contract.ApiToken;

namespace Tcms.Identity;

/// <summary>What an API-token call came to — the Java <c>ApiTokenService.Outcome</c>.</summary>
internal abstract record ApiTokenOutcome
{
    private ApiTokenOutcome()
    {
    }

    public sealed record Forbidden : ApiTokenOutcome;

    /// <summary>The token, or the project it would be pinned to, is not in this company — absent and another company's alike.</summary>
    public sealed record NotFound : ApiTokenOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ApiTokenOutcome;

    /// <summary>A new token, with its secret: the only answer that ever carries one.</summary>
    public sealed record Issued(IssuedApiTokenView View) : ApiTokenOutcome;

    /// <summary>Revoked now, or already: a second revoke keeps the first timestamp.</summary>
    public sealed record Revoked : ApiTokenOutcome;

    public sealed record Listed(IReadOnlyList<TokenView> Views) : ApiTokenOutcome;
}
