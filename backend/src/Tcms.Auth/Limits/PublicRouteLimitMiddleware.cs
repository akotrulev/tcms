using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Tcms.Http;

namespace Tcms.Auth.Limits;

/// <summary>
/// Bounds every unauthenticated route under <c>/api/v1/auth/</c> but sign-in and sign-out — the Java
/// <c>PublicRouteLimitFilter</c>. Sign-in has <see cref="SignInGuard"/>, which needs the outcome.
/// </summary>
/// <remarks>
/// <para>Three buckets, in order: <b>per real client address</b> first, so one source over its own limit spends nothing
/// everybody shares; <b>global</b>, the bound that makes guessing many token values slow — and what bounds the per-token map,
/// since a new key costs a global permit before it gets a bucket; <b>per token value</b>, whose refusal hands the global
/// permit back, so one hammered link does not take the instance's allowance with it.</para>
/// <para>The 429 is written before dispatch: nothing ran, and the call may be retried as-is after <c>Retry-After</c>. A 404
/// on an invitation route — this surface's failed authentication — is logged on the way out, with the token templated.</para>
/// <para>An upload link is not bounded here: its token is 256 random bits and an unknown one costs one indexed read. Its
/// path is templated in the request span all the same, as is a GitHub delivery's (plan 038): its signature is the credential and
/// the receiver is bounded by its body cap.</para>
/// </remarks>
internal sealed class PublicRouteLimitMiddleware : IMiddleware
{
    private readonly RateLimitOptions limits;
    private readonly TimeProvider time;
    private readonly AbuseLog abuse;
    private readonly KeyedBuckets<string> addresses;
    private readonly GcraBucket global;
    private readonly KeyedBuckets<string> tokens;

    public PublicRouteLimitMiddleware(
        IOptions<RateLimitOptions> options, TimeProvider time, AbuseLog abuse, ILogger<PublicRouteLimitMiddleware> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        limits = options.Value;
        this.time = time;
        this.abuse = abuse;
        var open = limits.Unauthenticated;
        addresses = new KeyedBuckets<string>("client address", open.AddressBurst, open.AddressRequestsPerMinute, open.MaxTrackedKeys, logger);
        global = new GcraBucket(open.RouteBurst, open.RouteRequestsPerMinute);
        tokens = new KeyedBuckets<string>(
            "invitation token or OAuth state", open.TokenBurst, open.TokenRequestsPerMinute, open.MaxTrackedKeys, logger);
    }

    public int TrackedTokens => tokens.Count;

    /// <summary>The routes this bounds: <c>/api/v1/auth/…</c> except sign-in, which has its guard, and sign-out.</summary>
    public static bool Covers(PathString path) =>
        path.StartsWithSegments(PublicRoutes.AuthPrefix, StringComparison.Ordinal)
        && !path.Equals(PublicRoutes.AuthPrefix + "/login", StringComparison.Ordinal)
        && !path.Equals(PublicRoutes.AuthPrefix + "/logout", StringComparison.Ordinal);

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        if (!Covers(context.Request.Path))
        {
            if (PublicRoute.CarriesAnUploadToken(context.Request.Path) || PublicRoute.CarriesAHookId(context.Request.Path))
            {
                TemplateTheRequestSpan(context, PublicRoute.Of(context.Request));
            }

            await next(context);
            return;
        }

        var route = PublicRoute.Of(context.Request);
        TemplateTheRequestSpan(context, route);
        if (limits.Enabled && Admit(context, route) is { } refusal)
        {
            abuse.RateLimited(context, route.Route, refusal.Limit, refusal.Decision.RetryAfterSeconds);
            await RefuseAsync(context, refusal.Decision.RetryAfterSeconds);
            return;
        }

        await next(context);
        if (context.Response.StatusCode == StatusCodes.Status404NotFound && route.Token is not null
            && route.Route.StartsWith(PublicRoute.Invitations, StringComparison.Ordinal))
        {
            abuse.AuthFailed(context, route.Route, "token_not_redeemable");
        }
    }

    /// <summary>The server span records the path as sent; the log's templated one replaces it.</summary>
    private static void TemplateTheRequestSpan(HttpContext context, PublicRoute route) =>
        context.Features.Get<IHttpActivityFeature>()?.Activity.SetTag("url.path", route.Route);

    private Refusal? Admit(HttpContext context, PublicRoute route)
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        if (ClientAddress.KeyOf(context.Connection.RemoteIpAddress) is { } address
            && addresses.Spend(address, now) is { Allowed: false } byAddress)
        {
            return new Refusal(byAddress, SignInGuard.AddressLimit);
        }

        if (global.Spend(now) is { Allowed: false } overall)
        {
            return new Refusal(overall, SignInGuard.GlobalLimit);
        }

        if (route.Token is { } token && tokens.Spend(token, now) is { Allowed: false } byToken)
        {
            global.Refund();
            return new Refusal(byToken, "token");
        }

        return null;
    }

    private static Task RefuseAsync(HttpContext context, long seconds)
    {
        context.Response.Headers[HeaderNames.RetryAfter] = seconds.ToString(CultureInfo.InvariantCulture);
        return ProblemResults.TooManyRequests(
                $"Too many requests. Wait {seconds} second{(seconds == 1 ? string.Empty : "s")} and try again. Nothing was changed by this call.")
            .ExecuteAsync(context);
    }

    private sealed record Refusal(RateDecision Decision, string Limit);
}
