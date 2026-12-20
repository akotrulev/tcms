using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;

namespace Tcms.Auth;

/// <summary>
/// Authenticates an API token (<see cref="ApiTokenAuthenticator"/>) — the Java <c>ApiTokenAuthenticationFilter</c>. The
/// principal carries the same claims a session does: <c>sub</c> is the token's <strong>owner</strong> and <c>co</c> its
/// company, so every endpoint reads the caller one way; <c>tkn</c> marks it a token. The token's bound — role and project —
/// is entered into <see cref="TokenContext"/>, where the permission evaluator and the rate limit read it, and never into
/// the claims: a grant there would be a second authorization path.
/// </summary>
/// <remarks>
/// A refused token is left unauthenticated rather than failed: the deny-by-default gate answers the 401, so there is one
/// refusal path for an unknown, revoked or expired credential, and nothing to tell them apart by.
/// </remarks>
internal sealed class ApiTokenHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggers,
    UrlEncoder encoder,
    ApiTokenAuthenticator authenticator,
    CompanyContext companyContext,
    TokenContext tokenContext)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggers, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (BearerCredential.Of(Request) is not { } bearer)
        {
            return AuthenticateResult.NoResult();
        }

        using var activity = AuthTelemetry.Source.StartActivity(AuthTelemetry.AuthenticateSpan);
        activity?.SetTag(TelemetryAttributes.Method, AuthTelemetry.MethodApiToken);
        if (await authenticator.AuthenticateAsync(bearer, Context.RequestAborted) is not { } token)
        {
            activity?.SetTag(TelemetryAttributes.Outcome, AuthTelemetry.OutcomeRefused);
            return AuthenticateResult.NoResult();
        }

        companyContext.EnterCompany(token.CompanyId);
        tokenContext.Enter(token);
        activity?.SetTag(TelemetryAttributes.CompanyId, token.CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, token.OwnerId);
        activity?.SetTag(TelemetryAttributes.Outcome, AuthTelemetry.OutcomeSuccess);
        var identity = new ClaimsIdentity(
            [
                new Claim(TcmsClaims.Subject, token.OwnerId.ToString("D")),
                new Claim(TcmsClaims.Company, token.CompanyId.ToString("D")),
                new Claim(TcmsClaims.Token, token.TokenId.ToString("D")),
            ],
            Scheme.Name,
            TcmsClaims.Subject,
            roleType: null);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
