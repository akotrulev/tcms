using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Tcms.Auth.Limits;

namespace Tcms.Auth.UnitTests;

/// <summary>
/// The public <c>/auth</c> routes' three buckets. Ported from <c>backend/src/test/java/com/tcms/auth/PublicRouteLimitFilterTest.java</c>.
/// </summary>
[TestFixture]
public sealed class PublicRouteLimitMiddlewareTests
{
    private const string Invitation = "/api/v1/auth/invitations/";

    private FakeTimeProvider clock = null!;
    private PublicRouteLimitMiddleware limiter = null!;
    private int dispatched;

    [SetUp]
    public void StartTheClock()
    {
        clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 3, 10, 0, 0, TimeSpan.Zero));
        limiter = Limiter(enabled: true);
        dispatched = 0;
    }

    [Test]
    public async Task Should_RefuseTheSixthWithTheWait_When_OneTokenIsAskedPastItsBurst()
    {
        var within = await StatusesAsync(Invitation + "abc", null, 5);
        var refused = await SendAsync(Invitation + "abc", null);

        Assert.Multiple(() =>
        {
            Assert.That(within, Is.All.EqualTo(StatusCodes.Status404NotFound));
            Assert.That(refused.Response.StatusCode, Is.EqualTo(StatusCodes.Status429TooManyRequests));
            Assert.That(refused.Response.Headers.RetryAfter.ToString(), Is.EqualTo("6"), "one permit at ten a minute");
            Assert.That(dispatched, Is.EqualTo(5), "the refused call reached no endpoint");
        });
    }

    [Test]
    public async Task Should_LeaveOtherTokensAlone_When_OneIsHammered()
    {
        await StatusesAsync(Invitation + "abc", null, 6);

        Assert.That((await SendAsync(Invitation + "xyz/accept", null)).Response.StatusCode, Is.EqualTo(StatusCodes.Status404NotFound));
    }

    [Test]
    public async Task Should_KeyTheCallbackByItsState_When_ACallbackIsAsked()
    {
        await StatusesAsync("/api/v1/auth/social/github/callback", null, 5, "?state=s1");

        await Assert.MultipleAsync(async () =>
        {
            Assert.That((await SendAsync("/api/v1/auth/social/github/callback", null, "?state=s1")).Response.StatusCode,
                Is.EqualTo(StatusCodes.Status429TooManyRequests));
            Assert.That((await SendAsync("/api/v1/auth/social/github/callback", null, "?state=s2")).Response.StatusCode,
                Is.EqualTo(StatusCodes.Status404NotFound));
        });
    }

    [Test]
    public async Task Should_RefuseEveryToken_When_TheGlobalBucketIsSpent()
    {
        for (var i = 0; i < 60; i++)
        {
            await SendAsync(Invitation + "t" + i, null);
        }

        var refused = await SendAsync(Invitation + "fresh", null);

        Assert.Multiple(() =>
        {
            Assert.That(refused.Response.StatusCode, Is.EqualTo(StatusCodes.Status429TooManyRequests));
            Assert.That(refused.Response.Headers.RetryAfter.ToString(), Is.EqualTo("1"), "one permit at 120 a minute rounds up");
        });
    }

    [Test]
    public async Task Should_HandTheGlobalPermitBack_When_ATokenIsRefused()
    {
        await StatusesAsync(Invitation + "hammered", null, 5);
        await StatusesAsync(Invitation + "hammered", null, 100);
        var others = new List<int>();
        for (var i = 0; i < 55; i++)
        {
            others.Add((await SendAsync(Invitation + "other" + i, null)).Response.StatusCode);
        }

        Assert.That(others, Is.All.EqualTo(StatusCodes.Status404NotFound), "the hammered token's refusals cost the instance nothing");
    }

    [Test]
    public async Task Should_RefuseOneSource_When_ItIsOverItsAddressLimit()
    {
        for (var i = 0; i < 30; i++)
        {
            await SendAsync(Invitation + "a" + i, "203.0.113.9");
        }

        await Assert.MultipleAsync(async () =>
        {
            Assert.That((await SendAsync(Invitation + "b", "203.0.113.9")).Response.StatusCode, Is.EqualTo(StatusCodes.Status429TooManyRequests));
            Assert.That((await SendAsync(Invitation + "b", "198.51.100.4")).Response.StatusCode, Is.EqualTo(StatusCodes.Status404NotFound));
        });
    }

    [TestCase("/api/v1/auth/login")]
    [TestCase("/api/v1/auth/logout")]
    [TestCase("/api/v1/projects")]
    [TestCase("/actuator/health")]
    public async Task Should_LeaveTheRequestToItsOwnGuard_When_TheRouteIsNotOneItCovers(string path)
    {
        var statuses = await StatusesAsync(path, null, 200);

        Assert.That(statuses, Is.All.EqualTo(StatusCodes.Status404NotFound));
    }

    [Test]
    public async Task Should_CountNothing_When_Disabled()
    {
        limiter = Limiter(enabled: false);

        var statuses = await StatusesAsync(Invitation + "abc", null, 50);

        Assert.Multiple(() =>
        {
            Assert.That(statuses, Is.All.EqualTo(StatusCodes.Status404NotFound));
            Assert.That(limiter.TrackedTokens, Is.Zero);
        });
    }

    [TestCase(Invitation + "secret-token", "", Invitation + "{token}", "secret-token")]
    [TestCase(Invitation + "secret-token/accept", "", Invitation + "{token}/accept", "secret-token")]
    [TestCase("/api/v1/auth/sso/acme/callback", "?state=st", "/api/v1/auth/sso/acme/callback", "st")]
    [TestCase("/api/v1/auth/sso/acme/start", "", "/api/v1/auth/sso/acme/start", null)]
    [TestCase("/api/v1/upload-links/secret-token", "", "/api/v1/upload-links/{token}", null)]
    [TestCase("/API/v1/Upload-Links/secret-token/more", "", "/api/v1/upload-links/{token}", null)]
    [TestCase("/api/v1/hooks/github/0197f2f0-0000-7000-8000-000000000001", "", "/api/v1/hooks/github/{hookId}", null)]
    [TestCase("/API/v1/Hooks/GitHub/not-a-guid", "", "/api/v1/hooks/github/{hookId}", null)]
    public void Should_TemplateTheSecretOutOfTheRoute_When_ThePathCarriesOne(string path, string query, string route, string? token)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.QueryString = new QueryString(query.Length == 0 ? null : query);

        Assert.That(PublicRoute.Of(context.Request), Is.EqualTo(new PublicRoute(route, token)));
    }

    [TestCase(Invitation + "secret-token", Invitation + "{token}")]
    [TestCase(Invitation + "secret-token/accept", Invitation + "{token}/accept")]
    [TestCase("/api/v1/auth/providers", "/api/v1/auth/providers")]
    [TestCase("/api/v1/upload-links/secret-token", "/api/v1/upload-links/{token}")]
    [TestCase("/api/v1/hooks/github/0197f2f0-0000-7000-8000-000000000001", "/api/v1/hooks/github/{hookId}")]
    public async Task Should_KeepTheTokenOutOfTheRequestSpan_When_ThePathIsOnAPublicRoute(string path, string traced)
    {
        using var span = new Activity("request").Start();
        span.SetTag("url.path", path);
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Features.Set<IHttpActivityFeature>(new RequestSpan { Activity = span });

        await limiter.InvokeAsync(context, NotFound);

        Assert.That(span.GetTagItem("url.path"), Is.EqualTo(traced));
    }

    [Test]
    public void Should_BoundTheTokenKey_When_TheValueIsLongerThanAnyIssued()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = Invitation + new string('t', 500);

        Assert.That(PublicRoute.Of(context.Request).Token, Has.Length.EqualTo(128));
    }

    private PublicRouteLimitMiddleware Limiter(bool enabled) =>
        new(LimitOptions.Of(enabled: enabled), clock, new AbuseLog(NullLoggerFactory.Instance), NullLogger<PublicRouteLimitMiddleware>.Instance);

    private async Task<List<int>> StatusesAsync(string path, string? address, int count, string? query = null)
    {
        var statuses = new List<int>();
        for (var i = 0; i < count; i++)
        {
            statuses.Add((await SendAsync(path, address, query)).Response.StatusCode);
        }

        return statuses;
    }

    private async Task<HttpContext> SendAsync(string path, string? address, string? query = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = path;
        context.Request.QueryString = new QueryString(query);
        context.Connection.RemoteIpAddress = address is null ? IPAddress.Loopback : IPAddress.Parse(address);
        context.Response.Body = new MemoryStream();
        await limiter.InvokeAsync(context, NotFound);
        return context;
    }

    private sealed class RequestSpan : IHttpActivityFeature
    {
        public required Activity Activity { get; set; }
    }

    private Task NotFound(HttpContext context)
    {
        dispatched++;
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }
}
