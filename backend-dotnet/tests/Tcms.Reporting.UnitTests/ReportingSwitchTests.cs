using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tcms.Tenancy;

namespace Tcms.Reporting.UnitTests;

/// <summary><c>Tcms:Reporting:Enabled</c> switches both scheduled jobs and the results handler together (plan 031 D5).</summary>
[TestFixture]
public sealed class ReportingSwitchTests
{
    [Test]
    public void Should_RegisterTheJobsAndTheHandler_When_NothingSwitchesThemOff()
    {
        var services = ReportingServices.Services();

        Assert.Multiple(() =>
        {
            Assert.That(Jobs(services), Is.EqualTo(new[] { typeof(ExecutionFactJob), typeof(ReportJobWorker) }));
            Assert.That(Handlers(services), Is.EqualTo(new[] { (OutboxEvents.ResultsChanged, typeof(FactRefreshOnResultsChanged)) }));
        });
    }

    [Test]
    public void Should_RegisterTheJobs_When_NoConfigurationIsPassed()
    {
        var services = new ServiceCollection();

        services.AddTcmsReporting();

        Assert.That(Jobs(services), Is.EqualTo(new[] { typeof(ExecutionFactJob), typeof(ReportJobWorker) }));
    }

    [Test]
    public void Should_RegisterNeither_When_Disabled()
    {
        var services = ReportingServices.Services(("Tcms:Reporting:Enabled", "false"));

        Assert.Multiple(() =>
        {
            Assert.That(Jobs(services), Is.Empty);
            Assert.That(Handlers(services), Is.Empty);
        });
    }

    private static IEnumerable<Type?> Jobs(ServiceCollection services) =>
        services.Where(service => service.ServiceType == typeof(IHostedService)
                && service.ImplementationType?.Assembly == typeof(ExecutionFactJob).Assembly)
            .Select(service => service.ImplementationType);

    private static IEnumerable<(string, Type)> Handlers(ServiceCollection services) =>
        services.Select(service => service.ImplementationInstance)
            .OfType<OutboxHandlerRegistration>()
            .Select(registration => (registration.EventType, registration.HandlerType));
}
