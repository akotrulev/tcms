using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;
using Tcms.Auth.Limits;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;

namespace Tcms.Auth;

/// <summary>
/// <c>POST /auth/login</c> and <c>POST /auth/logout</c> — the Java <c>AuthController</c>. Both are public
/// (<see cref="PublicRoutes"/>): signing in is what you do without a session.
/// </summary>
public static class AuthEndpoints
{
    private const string NotBlank = "must not be blank";

    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/auth/login", LoginAsync);
        api.MapPost("/auth/logout", Logout);
        return api;
    }

    /// <summary>
    /// Signs in — or refuses before verifying anything, 429 with <c>Retry-After</c>, when <see cref="SignInGuard"/> says this
    /// account, this address or the instance has failed too often. Which bound refused goes to the log and the metric, never
    /// to the caller. A failed sign-in is a bodiless 401: any detail turns the form into a directory of who exists here.
    /// </summary>
    /// <remarks>Sign-in is instance-level work: the request runs in the instance scope unless a presented session has
    /// already given it a company.</remarks>
    internal static async Task<IResult> LoginAsync(
        LoginBody body,
        HttpContext http,
        SignInGuard guard,
        PasswordSignIn signIn,
        CurrentUserService currentUser,
        CompanyContext companyContext,
        AbuseLog abuse,
        CancellationToken cancellationToken)
    {
        if (body.Email is not { } email || body.Password is not { } password
            || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return ProblemResults.BadRequest(BlankFields(body));
        }

        using var activity = AuthTelemetry.Source.StartActivity(AuthTelemetry.SignInSpan);
        activity?.SetTag(TelemetryAttributes.Method, AuthTelemetry.MethodPassword);
        var route = http.Request.Path.Value ?? string.Empty;
        var admission = guard.Admit(email, ClientAddress.KeyOf(http.Connection.RemoteIpAddress));
        if (admission is SignInRefused refused)
        {
            var seconds = (long)refused.RetryAfter.TotalSeconds;
            abuse.RateLimited(http, route, refused.Limit, seconds);
            Count(activity, refused.Limit == SignInGuard.AccountLimit ? AuthTelemetry.OutcomeLocked : AuthTelemetry.OutcomeThrottled);
            return TooManyAttempts(http, seconds);
        }

        if (companyContext is { CompanyId: null, IsInstance: false })
        {
            companyContext.EnterInstance();
        }

        if (await signIn.AuthenticateAsync(email, password, body.RememberMe == true, cancellationToken) is not { } signedIn)
        {
            abuse.AuthFailed(http, route, "bad_credentials");
            Count(activity, AuthTelemetry.OutcomeRefused);
            return Results.Unauthorized();
        }

        ((SignInAdmitted)admission).Pass.Succeeded();
        activity?.SetTag(TelemetryAttributes.UserId, signedIn.UserId);
        Count(activity, AuthTelemetry.OutcomeSuccess);
        return Results.Ok(new AuthResult(
            signedIn.Session.ExpiresAt,
            signedIn.Session.Token,
            await currentUser.DescribeAsync(signedIn.UserId, signedIn.CompanyId, cancellationToken)));
    }

    /// <summary>
    /// Ends the session as far as this endpoint can, which is not far: the token is stateless and nothing server-side holds
    /// it. Saying 204 and nothing more is honest; the immediate revocation lever is the <c>pv</c> epoch.
    /// </summary>
    internal static IResult Logout() => Results.NoContent();

    private static Dictionary<string, IReadOnlyList<string>> BlankFields(LoginBody body)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(body.Email))
        {
            errors["email"] = [NotBlank];
        }

        if (string.IsNullOrWhiteSpace(body.Password))
        {
            errors["password"] = [NotBlank];
        }

        return errors;
    }

    /// <summary>
    /// The same sentence for every bound, so the response cannot say whether it was the account, the address or the
    /// instance — and since the account key is the address as typed, a lock looks the same whether or not it exists.
    /// </summary>
    private static ProblemResult TooManyAttempts(HttpContext http, long seconds)
    {
        var wait = seconds < 120
            ? $"{seconds} second{(seconds == 1 ? string.Empty : "s")}"
            : $"{(seconds + 59) / 60} minutes";
        http.Response.Headers[HeaderNames.RetryAfter] = seconds.ToString(CultureInfo.InvariantCulture);
        return ProblemResults.TooManyRequests($"Too many sign-in attempts. Wait {wait} and try again.");
    }

    private static void Count(Activity? activity, string outcome)
    {
        activity?.SetTag(TelemetryAttributes.Outcome, outcome);
        AuthTelemetry.SignIns.Add(
            1,
            new KeyValuePair<string, object?>(TelemetryAttributes.Method, AuthTelemetry.MethodPassword),
            new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));
    }
}
