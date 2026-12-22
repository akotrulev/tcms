using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Assist;

namespace Tcms.Server.UnitTests;

/// <summary>
/// Plan 039: on the host as built, the assist operations answer <c>404</c> with AI off, <c>GET /assist</c> answers either
/// way, and the seeded model list is what the picker will show.
/// </summary>
[TestFixture]
public sealed class AssistSwitchTests
{
    private const string NeverOpened = "--ConnectionStrings:App=Host=never.invalid;Database=tcms;Username=tcms_app";
    private const string Secret = "--Tcms:Assist:GatewaySecret=0123456789abcdef0123456789abcdef";
    private const string Jwt = "--Tcms:Auth:Jwt:Secret=abcdef0123456789abcdef0123456789abcdef0123456789";
    private const string Key = "--Tcms:Assist:SecretKey=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

    [TestCase("POST /api/v1/assist/sessions")]
    [TestCase("POST /api/v1/assist/gateway/jobs/claim")]
    [TestCase("GET /api/v1/me/assistants/current")]
    [TestCase("PUT /api/v1/projects/{}/server-agent")]
    [TestCase("GET /api/v1/projects/{}/ai-jobs/{}")]
    public async Task Should_Answer404_When_AiIsOffAndTheAssistOperationIsCalled(string route)
    {
        Assert.That(await CallAsync([NeverOpened, Jwt], route), Is.EqualTo(StatusCodes.Status404NotFound));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Should_AnswerTheStatusRead_When_AiIsOnOrOff(bool enabled)
    {
        string[] args = enabled ? [NeverOpened, "--Tcms:Assist:Enabled=true", Secret, Key] : [NeverOpened];

        Assert.That(await CallAsync(args, "GET /api/v1/assist"), Is.EqualTo(StatusCodes.Status200OK));
    }

    private static async Task<int> CallAsync(string[] args, string route)
    {
        await using var app = await TcmsApp.BuildAsync(args, CancellationToken.None);
        var endpoint = RouteTable.Endpoints(app).Single(candidate => RouteTable.Keys(candidate).Contains(route));
        await using var scope = app.Services.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider, Response = { Body = new MemoryStream() } };

        http.Request.RouteValues["projectId"] = Guid.Empty.ToString();
        http.Request.RouteValues["jobId"] = Guid.Empty.ToString();

        http.Request.ContentType = "application/json";
        http.Request.Body = new MemoryStream("{}"u8.ToArray());
        http.Request.ContentLength = 2;
        http.Features.Set<IHttpRequestBodyDetectionFeature>(new WithABody());

        await endpoint.RequestDelegate!(http);

        return http.Response.StatusCode;
    }

    private sealed class WithABody : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }

    [Test]
    public async Task Should_SeedAModelForEveryProvider_When_NothingConfiguresModels()
    {
        await using var app = await TcmsApp.BuildAsync([NeverOpened], CancellationToken.None);

        var models = app.Services.GetRequiredService<IOptions<AssistOptions>>().Value.Models;

        Assert.That(
            models.Select(model => $"{model.Provider}/{model.Id}"),
            Is.EqualTo(new[]
            {
                "anthropic/claude-sonnet-5-5", "anthropic/claude-haiku-5-5", "openai/gpt-6.2-sol", "google/gemini-4-neon",
                "anthropic/claude-opus-5-5", "openrouter/openrouter/auto",
            }));
    }

    [Test]
    public async Task Should_RefuseToStart_When_AiIsOnWithNoGatewaySecret()
    {
        await using var app = await TcmsApp.BuildAsync([NeverOpened, "--Tcms:Assist:Enabled=true", Key], CancellationToken.None);

        Assert.That(
            () => app.Services.GetRequiredService<IOptions<AssistOptions>>().Value,
            Throws.TypeOf<OptionsValidationException>().With.Message.Contains("Tcms:Assist:GatewaySecret is required"));
    }
}
