using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Http;

namespace Tcms.Assist.UnitTests;

[TestFixture]
public sealed class AssistSurfaceTests
{
    [TestCase("GET", "/assist", false)]
    [TestCase("POST", "/assist/sessions", true)]
    [TestCase("GET", "/assist/gateway/models", true)]
    [TestCase("POST", "/assist/gateway/jobs/claim", true)]
    [TestCase("POST", "/assist/gateway/leases/{leaseId}/result", true)]
    [TestCase("GET", "/me/assistants/current", true)]
    [TestCase("DELETE", "/me/assistants/current", true)]
    [TestCase("GET", "/projects/{projectId}/server-agent", true)]
    [TestCase("POST", "/projects/{projectId}/server-agent/check", true)]
    [TestCase("GET", "/projects/{projectId}/ai-jobs", true)]
    [TestCase("POST", "/projects/{projectId}/ai-jobs/{jobId}/claim", true)]
    [TestCase("GET", "/me/assistants", false)]
    [TestCase("DELETE", "/me/assistants/{assistantId}", false)]
    [TestCase("GET", "/projects/{projectId}", false)]
    [TestCase("GET", "/assistants", false)]
    public void Should_SwitchOnlyTheAiOperations_When_AiIsOff(string method, string path, bool switched) =>
        Assert.That(AssistSurface.IsSwitchedByAi(method, path), Is.EqualTo(switched));

    [TestCase(false, "POST", "/assist/sessions", 404)]
    [TestCase(true, "POST", "/assist/sessions", 501)]
    [TestCase(false, "GET", "/assist", 501)]
    [TestCase(false, "GET", "/projects/{projectId}", 501)]
    public async Task Should_AnswerTheStatus_When_AStubIsCalledWithAiOnOrOff(bool enabled, string method, string path, int status)
    {
        await using var app = WebApplication.CreateBuilder().Build();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IOptions<AssistOptions>>(Options.Create(new AssistOptions { Enabled = enabled }));
        await using var provider = services.BuildServiceProvider();
        app.MapGroup("/api/v1")
            .MapMethods(path, [method], () => ProblemResults.NotImplemented($"{method} {path}"))
            .GateWhenAiIsOff(method, path);
        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Single();
        var http = new DefaultHttpContext { RequestServices = provider, Response = { Body = new MemoryStream() } };

        await endpoint.RequestDelegate!(http);

        Assert.That(http.Response.StatusCode, Is.EqualTo(status));
    }
}
