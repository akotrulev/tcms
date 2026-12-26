using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class RequestConnectionMiddlewareTests
{
    [Test]
    public async Task Should_LeaveTheBodyAlone_When_TheRequestIsAnonymous()
    {
        using var sent = new MemoryStream();
        var context = new DefaultHttpContext { Request = { Body = sent } };
        Stream? seen = null;

        await new RequestConnectionMiddleware(new RequestConnection()).InvokeAsync(context, inner =>
        {
            seen = inner.Request.Body;
            return Task.CompletedTask;
        });

        Assert.That(seen, Is.SameAs(sent));
    }

    [Test]
    public async Task Should_ReadTheSendersBytes_When_TheRequestIsAuthenticated()
    {
        using var sent = new MemoryStream([1, 2, 3]);
        var context = Authenticated(sent);
        var read = new MemoryStream();

        await new RequestConnectionMiddleware(new RequestConnection())
            .InvokeAsync(context, inner => inner.Request.Body.CopyToAsync(read));

        Assert.That(read.ToArray(), Is.EqualTo(new byte[] { 1, 2, 3 }));
    }

    [Test]
    public void Should_PutTheBodyBack_When_TheRequestFails()
    {
        using var sent = new MemoryStream();
        var context = Authenticated(sent);

        Assert.ThrowsAsync<InvalidOperationException>(() => new RequestConnectionMiddleware(new RequestConnection())
            .InvokeAsync(context, _ => throw new InvalidOperationException()));

        Assert.That(context.Request.Body, Is.SameAs(sent));
    }

    private static DefaultHttpContext Authenticated(Stream body) => new()
    {
        User = new ClaimsPrincipal(new ClaimsIdentity("test")),
        Request = { Body = body },
    };
}
