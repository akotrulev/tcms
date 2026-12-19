using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tcms.Repository.Health;
using Tcms.Tenancy;

namespace Tcms.Repository.UnitTests.Health;

/// <summary>What <c>AddTcmsRepository()</c> registers for case health, and what <c>Tcms:CaseHealth:Enabled</c> takes away.</summary>
[TestFixture]
public sealed class CaseHealthRegistrationTests
{
    private static IConfiguration Configured(string? enabled) =>
        new ConfigurationBuilder().AddInMemoryCollection(enabled is null ? [] : new Dictionary<string, string?> { ["Tcms:CaseHealth:Enabled"] = enabled }).Build();

    [TestCase(null)]
    [TestCase("true")]
    public async Task Should_RegisterTheJobAndBothHandlers_When_Enabled(string? enabled)
    {
        await using var provider = RepositoryServices.Build(Configured(enabled));
        var registrations = provider.GetServices<OutboxHandlerRegistration>().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(provider.GetServices<IHostedService>().OfType<CaseHealthJob>().Count(), Is.EqualTo(1));
            Assert.That(registrations.Select(registration => registration.EventType), Is.EquivalentTo(new[] { OutboxEvents.ResultsChanged, OutboxEvents.DocLinksChanged }));
            Assert.That(
                registrations.Select(registration => registration.HandlerType),
                Is.EquivalentTo(new[] { typeof(HealthRecomputeOnResultsChanged), typeof(HealthRecomputeOnLinksChanged) }));
        });
    }

    [Test]
    public async Task Should_RegisterNeither_When_Disabled()
    {
        await using var provider = RepositoryServices.Build(Configured("false"));

        Assert.Multiple(() =>
        {
            Assert.That(provider.GetServices<IHostedService>().OfType<CaseHealthJob>(), Is.Empty, "the Java scheduler bean was off");
            Assert.That(provider.GetServices<OutboxHandlerRegistration>().Select(registration => registration.EventType), Is.EquivalentTo(Array.Empty<string>()), "an event of either type then has no handler and is parked, as the Java's was");
        });
    }

    [Test]
    public async Task Should_ResolveTheRecomputeAndEveryFactSource_When_ARequestScopeIsOpened()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;

        Assert.Multiple(() =>
        {
            Assert.That(services.GetRequiredService<ICaseHealthRecompute>(), Is.TypeOf<CaseHealthRecomputeService>());
            Assert.That(services.GetRequiredService<IExecutionFacts>(), Is.TypeOf<ExecutionFacts>());
            Assert.That(services.GetRequiredService<IApprovalFacts>(), Is.TypeOf<ApprovalFacts>());
            Assert.That(services.GetRequiredService<IConditionDrift>(), Is.TypeOf<ConditionDrift>());
            Assert.That(services.GetRequiredService<ISpecLinkage>(), Is.TypeOf<SpecLinkage>());
            Assert.That(services.GetRequiredService<IOwnerStanding>(), Is.TypeOf<OwnerStanding>());
            Assert.That(services.GetRequiredService<ICaseCompleteness>(), Is.TypeOf<CaseCompleteness>());
            Assert.That(services.GetRequiredService<DocumentationFacts>(), Is.Not.Null);
        });
    }

    [TestCase(HealthTrigger.Schedule, "schedule")]
    [TestCase(HealthTrigger.ResultsChanged, "results_changed")]
    [TestCase(HealthTrigger.LinksChanged, "links_changed")]
    public void Should_TagTheMetricWithTheDocumentedName_When_ATriggerIsNamed(HealthTrigger trigger, string tag)
    {
        Assert.That(trigger.Tag(), Is.EqualTo(tag));
    }

    [Test]
    public void Should_Refuse_When_ATriggerIsUnknown()
    {
        Assert.That(() => ((HealthTrigger)99).Tag(), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }
}
