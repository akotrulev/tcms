using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Assist;

namespace Tcms.Server.UnitTests;

/// <summary>
/// Plan 039 B1: on the host as built, the assist operations answer the 501 stub with AI on and <c>404</c> with it off,
/// <c>GET /assist</c> answers the same either way, and the seeded model list is what the picker will show.
/// </summary>
[TestFixture]
public sealed class AssistSwitchTests
{
    private const string NeverOpened = "--ConnectionStrings:App=Host=never.invalid;Database=tcms;Username=tcms_app";
    private const string Secret = "--Tcms:Assist:GatewaySecret=0123456789abcdef0123456789abcdef";
    private const string Key = "--Tcms:Assist:SecretKey=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

    [TestCase(false, "POST /api/v1/assist/sessions", 404)]
    [TestCase(true, "POST /api/v1/assist/sessions", 501)]
    [TestCase(false, "POST /api/v1/assist/gateway/jobs/claim", 404)]
    [TestCase(true, "POST /api/v1/assist/gateway/jobs/claim", 501)]
    [TestCase(false, "GET /api/v1/me/assistants/current", 404)]
    [TestCase(true, "GET /api/v1/me/assistants/current", 501)]
    [TestCase(false, "PUT /api/v1/projects/{}/server-agent", 404)]
    [TestCase(true, "PUT /api/v1/projects/{}/server-agent", 501)]
    [TestCase(false, "GET /api/v1/projects/{}/ai-jobs/{}", 404)]
    [TestCase(true, "GET /api/v1/projects/{}/ai-jobs/{}", 501)]
    [TestCase(false, "GET /api/v1/assist", 501)]
    [TestCase(true, "GET /api/v1/assist", 501)]
    public async Task Should_Answer404OrThe501Stub_When_TheAssistOperationIsCalled(bool enabled, string route, int status)
    {
        string[] args = enabled ? [NeverOpened, "--Tcms:Assist:Enabled=true", Secret, Key] : [NeverOpened];
        await using var app = await TcmsApp.BuildAsync(args, CancellationToken.None);
        var endpoint = RouteTable.Endpoints(app).Single(candidate => RouteTable.Keys(candidate).Contains(route));
        await using var scope = app.Services.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider, Response = { Body = new MemoryStream() } };

        await endpoint.RequestDelegate!(http);

        Assert.That(http.Response.StatusCode, Is.EqualTo(status));
    }

    [Test]
    public async Task Should_SeedTheThreeAnthropicModelsFirst_When_NothingConfiguresModels()
    {
        await using var app = await TcmsApp.BuildAsync([NeverOpened], CancellationToken.None);

        var models = app.Services.GetRequiredService<IOptions<AssistOptions>>().Value.Models;

        Assert.That(
            models.Select(model => $"{model.Provider}/{model.Id}"),
            Is.EqualTo(new[] { "anthropic/claude-sonnet-5-5", "anthropic/claude-haiku-5-5", "anthropic/claude-opus-5-5" }));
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
