using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Tcms.Http;

namespace Tcms.Identity;

/// <summary>What an operation asks of the credential itself, before any permission.</summary>
public static class CredentialEndpoints
{
    /// <summary>
    /// Lets only a signed-in session through: an API token, a CI credential or an assistant credential is <c>403</c>. For the
    /// operations whose answer would outreach the credential that asked — a new session, a password, a way to sign in.
    /// </summary>
    public static RouteHandlerBuilder RequireSession(this RouteHandlerBuilder endpoint) =>
        Refusing(endpoint, TcmsClaims.Token, "This needs a signed-in session. A token or an assistant credential cannot do it.");

    /// <summary>Refuses the short assistant credential (plan 039), which must not mint or end longer-lived ones.</summary>
    public static RouteHandlerBuilder RefuseAssistantCredential(this RouteHandlerBuilder endpoint) =>
        Refusing(endpoint, TcmsClaims.Assistant, "An assistant credential cannot manage assistants.");

    private static RouteHandlerBuilder Refusing(RouteHandlerBuilder endpoint, string claim, string detail)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return endpoint.AddEndpointFilter(async (context, next) =>
            context.HttpContext.User.HasClaim(held => held.Type == claim)
                ? ProblemResults.Forbidden(detail)
                : await next(context));
    }
}
