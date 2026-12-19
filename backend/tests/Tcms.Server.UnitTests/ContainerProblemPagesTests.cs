using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Routing.Patterns;

namespace Tcms.Server.UnitTests;

[TestFixture]
public sealed class ContainerProblemPagesTests
{
    [TestCase(404, "No such endpoint")]
    [TestCase(405, "Method not allowed")]
    public async Task Should_WriteTheContainerProblem_When_NoRouteEndpointRan(int status, string title)
    {
        var httpContext = EmptyResponse(status);
        httpContext.SetEndpoint(status == 405
            ? new Endpoint(_ => Task.CompletedTask, EndpointMetadataCollection.Empty, "405 HTTP Method Not Supported")
            : null);

        await ContainerProblemPages.WriteAsync(new StatusCodeContext(httpContext, new StatusCodePagesOptions(), _ => Task.CompletedTask));

        Assert.Multiple(() =>
        {
            Assert.That(httpContext.Response.ContentType, Is.EqualTo("application/problem+json"));
            Assert.That(Body(httpContext), Does.Contain($"\"title\":\"{title}\""));
        });
    }

    [Test]
    public async Task Should_LeaveTheBodyEmpty_When_ARouteEndpointAnsweredWithoutOne()
    {
        var httpContext = EmptyResponse(404);
        httpContext.SetEndpoint(new RouteEndpoint(
            _ => Task.CompletedTask, RoutePatternFactory.Parse("/api/v1/cases/{caseId}"), 0, EndpointMetadataCollection.Empty, "case"));

        await ContainerProblemPages.WriteAsync(new StatusCodeContext(httpContext, new StatusCodePagesOptions(), _ => Task.CompletedTask));

        Assert.That(httpContext.Response.Body.Length, Is.Zero);
    }

    private static DefaultHttpContext EmptyResponse(int status) =>
        new() { Response = { StatusCode = status, Body = new MemoryStream() } };

    private static string Body(HttpContext httpContext)
    {
        httpContext.Response.Body.Position = 0;
        return new StreamReader(httpContext.Response.Body).ReadToEnd();
    }
}
