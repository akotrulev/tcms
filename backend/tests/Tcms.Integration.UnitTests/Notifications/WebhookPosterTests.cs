using System.Diagnostics;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Integration.Notifications;

namespace Tcms.Integration.UnitTests.Notifications;

/// <summary>The one post to a webhook, through the module's own <c>webhook</c> client. A webhook's path is its credential.</summary>
public sealed class WebhookPosterTests
{
    private const string Tail = "AcMeSeCrEtTaIl";

    private const string Public = "https://8.8.8.8/services/T0/B0/" + Tail;

    private static ServiceProvider Stubbed(StubHandler stub) =>
        IntegrationServices.Build(services => services.AddHttpClient("webhook").ConfigurePrimaryHttpMessageHandler(() => stub));

    private static async Task PostAsync(ServiceProvider provider, string url, CancellationToken cancellationToken = default)
    {
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<WebhookPoster>().PostAsync(url, "{}", cancellationToken);
    }

    [TestCase(Public)]
    [TestCase("http://127.0.0.1:1/services/" + Tail)]
    public async Task Should_PostTheJson_When_TheGuardWouldAllowOrRefuse(string url)
    {
        var stub = new StubHandler().Answers("ok");
        await using var provider = Stubbed(stub);

        await PostAsync(provider, url);

        Assert.That(stub.Requests, Is.EqualTo(new[] { new StubHandler.Sent(HttpMethod.Post, url, null, "application/json", "{}") }));
    }

    [Test]
    public async Task Should_QuoteTheAnswerAndNoAddress_When_TheWebhookRefuses()
    {
        var stub = new StubHandler().Answers($"no_service for {Public}" + new string('x', 900), HttpStatusCode.NotFound);
        await using var provider = Stubbed(stub);

        var failure = Assert.ThrowsAsync<WebhookDeliveryException>(() => PostAsync(provider, Public));

        Assert.That(failure!.Message, Does.StartWith("POST [redacted] answered 404: no_service for [redacted]").And.Not.Contain(Tail));
        Assert.That(failure.Message, Has.Length.LessThan(600));
    }

    [Test]
    public async Task Should_SayRedacted_When_TheConnectionFails()
    {
        var stub = new StubHandler().Answers(() => throw new HttpRequestException("Connection refused (127.0.0.1:1)"));
        await using var provider = Stubbed(stub);

        var failure = Assert.ThrowsAsync<WebhookDeliveryException>(() => PostAsync(provider, Public));

        Assert.That(failure!.Message, Is.EqualTo("POST [redacted] failed: Connection refused (127.0.0.1:1)"));
    }

    [Test]
    public async Task Should_BeAFailure_When_TheWebhookDoesNotAnswerInTime()
    {
        var stub = new StubHandler().Answers(() => throw new TaskCanceledException("timed out"));
        await using var provider = Stubbed(stub);

        Assert.ThrowsAsync<WebhookDeliveryException>(() => PostAsync(provider, Public));
    }

    [Test]
    public async Task Should_BeAFailure_When_TheStoredAddressIsNoUrl()
    {
        await using var provider = Stubbed(new StubHandler());

        var failure = Assert.ThrowsAsync<WebhookDeliveryException>(() => PostAsync(provider, "not a url"));

        Assert.That(failure!.Message, Does.Not.Contain("not a url"));
    }

    /// <summary>
    /// The host subscribes to <c>HttpClient</c>'s spans, whose <c>url.full</c> carries the path. Runs the module's real handler at a
    /// closed loopback port and reads every span of every source.
    /// </summary>
    [Test]
    public async Task Should_PutTheWebhookPathOnNoSpan_When_Posting()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);
        using var test = new Activity("test").Start();
        await using var provider = IntegrationServices.Build();

        Assert.ThrowsAsync<WebhookDeliveryException>(() => PostAsync(provider, "http://127.0.0.1:1/services/" + Tail));

        var tags = spans.Where(span => span.TraceId == test.TraceId)
            .SelectMany(span => span.TagObjects.Select(tag => $"{span.OperationName} {tag.Key}={tag.Value}"));
        Assert.That(tags, Has.None.Contains(Tail));
    }
}
