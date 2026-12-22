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
/// Authenticates an assistant credential (plan 039) and runs the request exactly as an API token's: the row's company, the
/// row's bound in <see cref="TokenContext"/> for the evaluator, the rate limit and the audit trail, and <c>tkn</c> on the
/// principal. <c>asst</c> marks it for the few operations that refuse it.
/// </summary>
internal sealed class AssistBearerHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggers,
    UrlEncoder encoder,
    AssistTokens tokens,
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
        activity?.SetTag(TelemetryAttributes.Method, AuthTelemetry.MethodAssistant);
        if (await tokens.VerifyAsync(bearer) is not { } claims
            || await authenticator.ResolveAsync(claims, Context.RequestAborted) is not { } token)
        {
            activity?.SetTag(TelemetryAttributes.Outcome, AuthTelemetry.OutcomeRefused);
            return AuthenticateResult.Fail("The assistant credential has expired, was withdrawn, or is not this instance's.");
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
                new Claim(TcmsClaims.Assistant, AssistTokens.Type),
            ],
            Scheme.Name,
            TcmsClaims.Subject,
            roleType: null);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
