using System.Diagnostics;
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
/// Authenticates a session token (HS256, <see cref="SessionTokens"/>) and runs the request in its company — the Java
/// resource server, <c>PermissionVersionFilter</c> and <c>CompanyContextFilter</c> in one place.
/// </summary>
/// <remarks>
/// <para>The company comes from the signed <c>co</c> claim, chosen server-side at sign-in from the account's own
/// memberships, and only from it: no parameter, header or path segment ever selects one. It is entered exactly once, on
/// success; a session with no <c>co</c> runs in the instance scope, where company-owned reads return nothing and the
/// SYSTEM term is all that resolves.</para>
/// <para>A presented token that fails — forged, foreign, expired, or predating a revocation — is a failure, not an
/// anonymous request: the request is refused 401 whatever the route, as the Java resource server did.</para>
/// </remarks>
internal sealed partial class SessionBearerHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggers,
    UrlEncoder encoder,
    SessionTokens tokens,
    SessionEpochs epochs,
    CompanyContext companyContext)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggers, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (BearerCredential.Of(Request) is not { } bearer)
        {
            return AuthenticateResult.NoResult();
        }

        using var activity = AuthTelemetry.Source.StartActivity(AuthTelemetry.AuthenticateSpan);
        activity?.SetTag(TelemetryAttributes.Method, AuthTelemetry.MethodSession);
        var claims = await tokens.VerifyAsync(bearer);
        if (claims is null)
        {
            return Refused(activity, "The session token is not this instance's, or has expired.");
        }

        if (!await epochs.IsCurrentAsync(claims.UserId, claims.PermissionVersion, Context.RequestAborted))
        {
            LogStaleSession(Logger, claims.UserId);
            return Refused(activity, "The session predates a change to what its account may do.");
        }

        if (claims.CompanyId is { } companyId)
        {
            companyContext.EnterCompany(companyId);
            activity?.SetTag(TelemetryAttributes.CompanyId, companyId);
        }
        else
        {
            companyContext.EnterInstance();
        }

        activity?.SetTag(TelemetryAttributes.UserId, claims.UserId);
        activity?.SetTag(TelemetryAttributes.Outcome, AuthTelemetry.OutcomeSuccess);
        var identity = new ClaimsIdentity(
            [
                new Claim(TcmsClaims.Subject, claims.UserId.ToString("D")),
                new Claim(TcmsClaims.PermissionVersion, claims.PermissionVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                .. claims.CompanyId is { } co ? [new Claim(TcmsClaims.Company, co.ToString("D"))] : Array.Empty<Claim>(),
            ],
            Scheme.Name,
            TcmsClaims.Subject,
            roleType: null);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }

    private static AuthenticateResult Refused(Activity? activity, string reason)
    {
        activity?.SetTag(TelemetryAttributes.Outcome, AuthTelemetry.OutcomeRefused);
        return AuthenticateResult.Fail(reason);
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Session refused for subject {UserId}: the token predates a change to what that account may do, or the account is no longer active")]
    private static partial void LogStaleSession(ILogger logger, Guid userId);
}
