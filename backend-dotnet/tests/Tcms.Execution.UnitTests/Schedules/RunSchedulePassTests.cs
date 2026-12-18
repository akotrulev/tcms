using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Tcms.Execution.Schedules;
using Tcms.Execution.UnitTests.Runs;
using Tcms.Tenancy;
using Tcms.Tenancy.Jobs;

namespace Tcms.Execution.UnitTests.Schedules;

/// <summary>
/// One company's sweep. The company loop and its per-company catch are <see cref="CompanyJobScope"/>'s, tested in
/// <c>Tcms.Tenancy</c>; here it is that each due schedule fires in a scope of its own, in that company, and that one failing
/// does not cost the next.
/// </summary>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class RunSchedulePassTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Company = TestIds.Of(1);
    private static readonly Guid First = TestIds.Of(2);
    private static readonly Guid Second = TestIds.Of(3);

    private readonly IRunScheduleFiring firing = Substitute.For<IRunScheduleFiring>();

    public RunSchedulePassTests() => firing.DueAsync(Now, Arg.Any<CancellationToken>()).Returns([First, Second]);

    [Test]
    public async Task Should_FireEachDueScheduleInItsCompany_When_TheSweepRuns()
    {
        var companies = new List<Guid?>();
        await using var provider = Provider(companies);

        await SweepAsync(provider, CancellationToken.None);

        await firing.Received(1).FireAsync(First, Now, Arg.Any<CancellationToken>());
        await firing.Received(1).FireAsync(Second, Now, Arg.Any<CancellationToken>());
        Assert.That(companies, Is.EqualTo(new Guid?[] { Company, Company, Company }), "the due read's scope and one per fire");
    }

    [Test]
    public async Task Should_FireTheNext_When_OneFails()
    {
        firing.FireAsync(First, Now, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("lock timeout"));
        await using var provider = Provider([]);

        await SweepAsync(provider, CancellationToken.None);

        await firing.Received(1).FireAsync(Second, Now, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_StopTheSweep_When_TheHostIsStopping()
    {
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();
        firing.FireAsync(First, Now, Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException());
        await using var provider = Provider([]);

        Assert.That(() => SweepAsync(provider, stopping.Token), Throws.InstanceOf<OperationCanceledException>());
        await firing.DidNotReceive().FireAsync(Second, Now, Arg.Any<CancellationToken>());
    }

    private static async Task SweepAsync(ServiceProvider provider, CancellationToken cancellationToken)
    {
        var scopes = provider.GetRequiredService<IServiceScopeFactory>();
        var pass = new RunSchedulePass(
            new CompanyJobScope(scopes, NullLogger<CompanyJobScope>.Instance),
            new ChildScopes(scopes),
            TimeProvider.System,
            NullLogger<RunSchedulePass>.Instance);
        await using var company = scopes.CreateAsyncScope();
        company.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Company);
        company.ServiceProvider.GetRequiredService<IRunScheduleFiring>();

        await pass.FireDueAsync(company.ServiceProvider, Now, cancellationToken);
    }

    /// <summary>Records the company of every scope that asks for the firing port.</summary>
    private ServiceProvider Provider(List<Guid?> companies)
    {
        var services = new ServiceCollection();
        services.AddScoped<CompanyContext>();
        services.AddScoped<ICompanyContext>(provider => provider.GetRequiredService<CompanyContext>());
        services.AddScoped(provider =>
        {
            companies.Add(provider.GetRequiredService<ICompanyContext>().CompanyId);
            return firing;
        });
        return services.BuildServiceProvider(validateScopes: true);
    }
}
