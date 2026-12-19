using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Tcms.Tenancy.Jobs;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class TenancyRegistrationTests
{
    [Test]
    public async Task Should_ResolveTheSameContextForReadersAndTheSetter_When_InOneScope()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(scope.ServiceProvider.GetRequiredService<ICompanyContext>(), Is.SameAs(scope.ServiceProvider.GetRequiredService<CompanyContext>()));
    }

    [Test]
    public async Task Should_ResolveThePortedSeams_When_TenancyIsRegistered()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.Multiple(() =>
        {
            Assert.That(scope.ServiceProvider.GetRequiredService<IOutbox>(), Is.TypeOf<Outbox>());
            Assert.That(scope.ServiceProvider.GetRequiredService<IDisplayKeys>(), Is.TypeOf<DisplayKeys>());
            Assert.That(scope.ServiceProvider.GetRequiredService<OutboxDispatcher>(), Is.Not.Null);
            Assert.That(provider.GetRequiredService<CompanyJobScope>(), Is.Not.Null);
            Assert.That(provider.GetServices<IHostedService>().OfType<OutboxDispatcherService>().Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_UseTheJavaDefaults_When_NothingIsConfigured()
    {
        await using var provider = TenancyServices.Build();

        var options = provider.GetRequiredService<IOptions<OutboxOptions>>().Value;

        Assert.Multiple(() =>
        {
            Assert.That(options.Enabled, Is.True);
            Assert.That(options.Interval, Is.EqualTo(TimeSpan.FromMinutes(1)));
            Assert.That(options.BatchSize, Is.EqualTo(100));
            Assert.That(options.Lease, Is.EqualTo(TimeSpan.FromMinutes(5)));
            Assert.That(options.MaxAttempts, Is.EqualTo(8));
            Assert.That(options.BackoffAfter(1), Is.EqualTo(TimeSpan.FromMinutes(1)));
            Assert.That(options.BackoffAfter(5), Is.EqualTo(TimeSpan.FromHours(6)));
        });
    }

    [Test]
    public async Task Should_RefuseToStart_When_TheConfiguredLeaseIsShorterThanTheInterval()
    {
        await using var provider = TenancyServices.Build(customize: services =>
            services.Configure<OutboxOptions>(options => options.Lease = TimeSpan.FromSeconds(10)));

        var refusal = Assert.Throws<OptionsValidationException>(() => _ = provider.GetRequiredService<IOptions<OutboxOptions>>().Value);

        Assert.That(refusal.Message, Does.Contain("delivered twice"));
    }
}
