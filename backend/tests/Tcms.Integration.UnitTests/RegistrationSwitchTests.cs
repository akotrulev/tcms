using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Integration.Tracker;
using Tcms.Project;

namespace Tcms.Integration.UnitTests;

/// <summary>The fault switch (plan 029 D4), the outbound clients' limits (D2) and the port this module answers.</summary>
[TestFixture]
public sealed class RegistrationSwitchTests
{
    private static IConfiguration Configuration(string? fake) => new ConfigurationBuilder()
        .AddInMemoryCollection([new("Tcms:Integration:Tracker:Fake", fake)])
        .Build();

    [TestCase(null)]
    [TestCase("false")]
    public async Task Should_UseTheRealAdapters_When_TheFakeIsNotAskedFor(string? fake)
    {
        await using var provider = IntegrationServices.Build(configuration: Configuration(fake));
        await using var scope = provider.CreateAsyncScope();

        Assert.That(
            scope.ServiceProvider.GetServices<ITrackerPort>().Select(port => port.GetType()),
            Is.EquivalentTo(new[] { typeof(JiraAdapter), typeof(AzureDevOpsAdapter) }));
    }

    [Test]
    public async Task Should_UseTheFakeAlone_When_ItIsSwitchedOn()
    {
        await using var provider = IntegrationServices.Build(configuration: Configuration("true"));
        await using var scope = provider.CreateAsyncScope();

        Assert.That(
            scope.ServiceProvider.GetServices<ITrackerPort>().Single(),
            Is.SameAs(provider.GetRequiredService<FakeTrackerAdapter>()));
    }

    [Test]
    public async Task Should_AnswerTheBindingDirectory_When_ProjectAsksForIt()
    {
        await using var provider = IntegrationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(scope.ServiceProvider.GetRequiredService<ITrackerBindingDirectory>(), Is.InstanceOf<TrackerBindings>());
    }

    [Test]
    public async Task Should_CapTheTrackerClient_When_ItIsCreated()
    {
        await using var provider = IntegrationServices.Build();
        var clients = provider.GetRequiredService<IHttpClientFactory>();

        using var tracker = clients.CreateClient(OutboundHttp.Tracker);
        using var webhook = clients.CreateClient(OutboundHttp.Webhook);

        Assert.Multiple(() =>
        {
            Assert.That(tracker.Timeout, Is.EqualTo(TimeSpan.FromSeconds(10)));
            Assert.That(tracker.MaxResponseContentBufferSize, Is.EqualTo(1024 * 1024));
            Assert.That(webhook.Timeout, Is.EqualTo(TimeSpan.FromSeconds(10)));
        });
    }

    [Test]
    public void Should_RefuseRedirectsAndBoundTheConnect_When_TheTrackerHandlerIsBuilt()
    {
        using var handler = OutboundHttp.Handler(followRedirects: false);

        Assert.Multiple(() =>
        {
            Assert.That(handler.AllowAutoRedirect, Is.False);
            Assert.That(handler.ConnectTimeout, Is.EqualTo(TimeSpan.FromSeconds(5)));
        });
    }
}
