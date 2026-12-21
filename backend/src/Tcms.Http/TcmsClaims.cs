using System.Security.Claims;

namespace Tcms.Http;

/// <summary>
/// The claims an authenticated request's principal carries, whatever authenticated it — the Java session's claim names,
/// so a session and an API token read the same way. The caller is always a person: for a token, its owner.
/// </summary>
public static class TcmsClaims
{
    /// <summary>The user id: the session's subject, or an API token's owner.</summary>
    public const string Subject = "sub";

    /// <summary>The company the request runs in; absent for a session of an account with no ACTIVE membership.</summary>
    public const string Company = "co";

    /// <summary>The session's <c>pv</c> revocation epoch.</summary>
    public const string PermissionVersion = "pv";

    /// <summary>Present only when an API token authenticated the request: the <c>api_token</c> id.</summary>
    public const string Token = "tkn";

    /// <summary>
    /// Present beside <see cref="Token"/> when the credential is a short assistant one (plan 039), not a stored secret.
    /// </summary>
    public const string Assistant = "asst";

    /// <summary>The calling user's id.</summary>
    /// <exception cref="InvalidOperationException">The principal is not authenticated: the endpoint was reached without
    /// the deny-by-default gate, which is a wiring defect, never a caller's mistake.</exception>
    public static Guid UserId(this ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return Guid.TryParse(principal.FindFirstValue(Subject), out var userId)
            ? userId
            : throw new InvalidOperationException("The request reached an authenticated endpoint with no authenticated subject.");
    }
}
