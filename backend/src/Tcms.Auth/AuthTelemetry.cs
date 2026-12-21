using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Auth;

/// <summary>
/// <c>Tcms.Auth</c>'s source and instruments (plan 026 §4, B3). Metrics carry bounded values only —
/// <see cref="TelemetryAttributes.Method"/>, <see cref="TelemetryAttributes.Outcome"/>, <see cref="Bucket"/> — and never an
/// id, an address or an email; the spans carry the user and company ids.
/// </summary>
internal static class AuthTelemetry
{
    /// <summary>One local sign-in, from the guard to the issued session.</summary>
    public const string SignInSpan = "auth.sign_in";

    /// <summary>One request's credential resolved to a principal (or not).</summary>
    public const string AuthenticateSpan = "auth.authenticate";

    /// <summary><c>tcms.auth.rate_limited</c>'s attribute: which bound refused.</summary>
    public const string Bucket = "bucket";

    /// <summary>One SSO callback, from the presented state to the landing (B4).</summary>
    public const string SsoCallbackSpan = "auth.sso.callback";

    /// <summary>One directory sign-in, from the throttle to the issued session (B4).</summary>
    public const string LdapBindSpan = "auth.ldap.bind";

    /// <summary>One social callback, either intent (B4).</summary>
    public const string SocialCallbackSpan = "auth.social.callback";

    public const string MethodPassword = "password";
    public const string MethodSso = "sso";
    public const string MethodLdap = "ldap";
    public const string MethodSocial = "social";
    public const string MethodSession = "session";
    public const string MethodApiToken = "api_token";
    public const string MethodAssistant = "assistant";

    public const string OutcomeSuccess = "success";
    public const string OutcomeRefused = "refused";
    public const string OutcomeLocked = "locked";
    public const string OutcomeThrottled = "throttled";

    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Auth");

    public static readonly Counter<long> SignIns = Module.Meter.CreateCounter<long>(
        "tcms.auth.sign_in", "{attempt}", "Sign-in attempts by method and outcome: success, refused, locked or throttled.");

    public static readonly Counter<long> RateLimited = Module.Meter.CreateCounter<long>(
        "tcms.auth.rate_limited", "{request}", "Requests a limit refused before anything ran, by the bucket that refused.");

    public static ActivitySource Source => Module.Source;

    /// <summary>One sign-in's outcome on its span and on <c>tcms.auth.sign_in</c>, by method.</summary>
    public static void CountSignIn(Activity? activity, string method, string outcome)
    {
        activity?.SetTag(TelemetryAttributes.Outcome, outcome);
        SignIns.Add(
            1,
            new KeyValuePair<string, object?>(TelemetryAttributes.Method, method),
            new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));
    }
}
