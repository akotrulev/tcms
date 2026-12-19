using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Auth.Ldap;

/// <summary><c>/auth/ldap/{providerId}/login</c> — the Java <c>LdapController</c>, public: the caller has no session yet.</summary>
public static class LdapEndpoints
{
    public static RouteGroupBuilder MapLdapEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/auth/ldap/{providerId:guid}/login", LoginAsync);
        return api;
    }

    /// <summary>A refusal is a bare 401 — no body, no cause — the password sign-in's rule, on a surface a stranger reaches.</summary>
    internal static async Task<IResult> LoginAsync(
        Guid providerId, DirectoryLoginBody body, HttpContext http, LdapLoginService ldap, AbuseLog abuse, CancellationToken cancellationToken)
    {
        if (body.Email is not { } email || body.Password is not { } password
            || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return ProblemResults.BadRequest(AuthEndpoints.BlankFields(body.Email, body.Password));
        }

        if (await ldap.SignInAsync(providerId, email, password, body.RememberMe == true, cancellationToken) is not { } signedIn)
        {
            abuse.AuthFailed(http, http.Request.Path.Value ?? string.Empty, "bad_credentials");
            return Results.Unauthorized();
        }

        return Results.Ok(signedIn);
    }
}
