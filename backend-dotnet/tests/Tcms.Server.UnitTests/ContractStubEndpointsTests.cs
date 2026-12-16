using System.Text.Json;

namespace Tcms.Server.UnitTests;

[TestFixture]
public sealed class ContractStubEndpointsTests
{
    private static readonly ContractOperation[] Operations =
    [
        new("GET", "/things/{thingId}"),
        new("POST", "/things"),
    ];

    [Test]
    public async Task Should_LeaveAnOperationAlone_When_AModuleMappedIt()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        var api = app.MapGroup("/api/v1");
        api.MapGroup("/things").MapGet("/{id:guid}", () => "ported");

        api.MapContractStubs(Operations);

        var stubbed = RouteTable.Endpoints(app)
            .Where(endpoint => endpoint.Metadata.GetMetadata<ContractStub>() is not null)
            .SelectMany(RouteTable.Keys);
        Assert.That(stubbed, Is.EqualTo(new[] { "POST /api/v1/things" }));
    }

    [Test]
    public async Task Should_AnswerTheNotImplementedProblem_When_AStubIsCalled()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        app.MapGroup("/api/v1").MapContractStubs(Operations);
        var stub = RouteTable.Endpoints(app).First(endpoint => endpoint.RoutePattern.RawText?.EndsWith("{thingId}", StringComparison.Ordinal) == true);
        var httpContext = new DefaultHttpContext { RequestServices = app.Services, Response = { Body = new MemoryStream() } };

        var invoke = stub.RequestDelegate ?? throw new InvalidOperationException("The stub has no request delegate.");

        await invoke(httpContext);

        httpContext.Response.Body.Position = 0;
        using var body = await JsonDocument.ParseAsync(httpContext.Response.Body);
        Assert.Multiple(() =>
        {
            Assert.That(httpContext.Response.StatusCode, Is.EqualTo(501));
            Assert.That(httpContext.Response.ContentType, Is.EqualTo("application/problem+json"));
            Assert.That(body.RootElement.GetProperty("type").GetString(), Is.EqualTo("not-implemented"));
            Assert.That(body.RootElement.GetProperty("detail").GetString(), Does.StartWith("GET /things/{thingId} "));
        });
    }
}
