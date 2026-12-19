using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Tcms.Auth.Limits;
using Tcms.Http;

namespace Tcms.Auth.UnitTests;

/// <summary>Only an API token is counted, and its 429 changes nothing (the Java <c>RateLimitFilter</c>).</summary>
[TestFixture]
public sealed class TokenRateLimitMiddlewareTests
{
    private const string TokenId = "d3000000-0000-4000-8000-000000000001";

    private TokenRateLimitMiddleware middleware = null!;
    private int dispatched;

    [SetUp]
    public void Build()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero));
        var limiter = new TokenRateLimiter(LimitOptions.Of(requestsPerMinute: 6, burst: 3), clock, NullLogger<TokenRateLimiter>.Instance);
        middleware = new TokenRateLimitMiddleware(limiter, new AbuseLog(NullLoggerFactory.Instance));
        dispatched = 0;
    }

    [Test]
    public async Task Should_RefuseBeforeDispatchWithTheWait_When_ATokenPassesItsBurst()
    {
        await SendAsync(TokenId, 3);

        var refused = await SendAsync(TokenId, 1);

        Assert.Multiple(() =>
        {
            Assert.That(refused.Response.StatusCode, Is.EqualTo(StatusCodes.Status429TooManyRequests));
            Assert.That(refused.Response.Headers.RetryAfter.ToString(), Is.EqualTo("10"), "one permit at six a minute");
            Assert.That(dispatched, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task Should_CountNothing_When_TheCallerHasASession()
    {
        var last = await SendAsync(null, 20);

        Assert.Multiple(() =>
        {
            Assert.That(last.Response.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
            Assert.That(dispatched, Is.EqualTo(20));
        });
    }

    private async Task<HttpContext> SendAsync(string? tokenId, int count)
    {
        HttpContext context = new DefaultHttpContext();
        for (var i = 0; i < count; i++)
        {
            context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                tokenId is null ? [] : [new Claim(TcmsClaims.Token, tokenId)], "test"));
            await middleware.InvokeAsync(context, _ =>
            {
                dispatched++;
                return Task.CompletedTask;
            });
        }

        return context;
    }
}
