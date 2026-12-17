using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Tcms.Http;

namespace Tcms.Auth.Limits;

/// <summary>
/// Bounds what one API token may ask for — the Java <c>RateLimitFilter</c>. Only a token is counted: the shape prevented is
/// an agent in a loop, which a person clicking cannot produce. Keyed on the token, not the company (one agent's loop would
/// refuse its colleagues' CI) nor the address (a runner fleet shares an egress).
/// </summary>
/// <remarks>
/// After authentication — a deactivated owner's token is 401'd, not counted — and before any endpoint, so a 429 from here is
/// the one failure in this API guaranteed to have changed nothing, and says so, with the wait in the prose as well as in
/// <c>Retry-After</c>: the CLI prints the detail, and a model handed no number retries at once.
/// </remarks>
internal sealed class TokenRateLimitMiddleware(TokenRateLimiter limiter, AbuseLog abuse) : IMiddleware
{
    public const string Limit = "api_token";

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        if (!Guid.TryParse(context.User.FindFirst(TcmsClaims.Token)?.Value, out var tokenId)
            || limiter.Check(tokenId) is not { Allowed: false } refused)
        {
            await next(context);
            return;
        }

        var seconds = refused.RetryAfterSeconds;
        abuse.RateLimited(context, context.Request.Path.Value ?? string.Empty, Limit, seconds);
        context.Response.Headers[HeaderNames.RetryAfter] = seconds.ToString(CultureInfo.InvariantCulture);
        await ProblemResults.TooManyRequests(
                $"This token has made too many requests. Wait {seconds} second{(seconds == 1 ? string.Empty : "s")} and try again. "
                + "Nothing was changed by this call.")
            .ExecuteAsync(context);
    }
}
