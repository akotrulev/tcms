using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Jobs;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class CompanyJobScopeTests
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000a001");
    private static readonly Guid Globex = Guid.Parse("0193f000-0000-7000-8000-00000000a002");
    private static readonly Guid Initech = Guid.Parse("0193f000-0000-7000-8000-00000000a003");

    [Test]
    public async Task Should_RunEachCompanyInItsOwnScopeSetToIt_When_TheLoopRuns()
    {
        await using var provider = TenancyServices.Build();
        var jobs = provider.GetRequiredService<CompanyJobScope>();
        var seen = new List<(Guid? Company, CompanyContext Context)>();

        var run = await jobs.RunEachAsync(
            [Acme, Globex],
            (services, _) =>
            {
                var context = services.GetRequiredService<CompanyContext>();
                seen.Add((context.CompanyId, context));
                return Task.CompletedTask;
            },
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(seen.Select(visit => visit.Company), Is.EqualTo(new Guid?[] { Acme, Globex }));
            Assert.That(seen[0].Context, Is.Not.SameAs(seen[1].Context), "one scope per company, never a company changed mid-scope");
            Assert.That(run, Is.EqualTo(new CompanyJobRun(2, 0)));
        });
    }

    [Test]
    public async Task Should_CarryOnWithTheNextCompany_When_OneCompanyFails()
    {
        await using var provider = TenancyServices.Build();
        var jobs = provider.GetRequiredService<CompanyJobScope>();
        var visited = new List<Guid>();

        var run = await jobs.RunEachAsync(
            [Acme, Globex, Initech],
            (services, _) =>
            {
                var company = services.GetRequiredService<ICompanyContext>().CompanyId ?? Guid.Empty;
                visited.Add(company);
                return company == Globex ? throw new TimeoutException("lock timeout") : Task.CompletedTask;
            },
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(visited, Is.EqualTo(new[] { Acme, Globex, Initech }), "one company's failure must not cost the ones after it");
            Assert.That(run, Is.EqualTo(new CompanyJobRun(3, 1)));
        });
    }

    [Test]
    public async Task Should_StopTheLoop_When_ShutdownIsRequested()
    {
        await using var provider = TenancyServices.Build();
        var jobs = provider.GetRequiredService<CompanyJobScope>();
        using var shutdown = new CancellationTokenSource();
        var visited = 0;

        Assert.ThrowsAsync<OperationCanceledException>(() => jobs.RunEachAsync(
            [Acme, Globex],
            async (_, token) =>
            {
                visited++;
                await shutdown.CancelAsync();
                token.ThrowIfCancellationRequested();
            },
            shutdown.Token));

        Assert.That(visited, Is.EqualTo(1), "shutdown is not one company's failure to log and step past");
    }

    [Test]
    public async Task Should_DisposeTheScope_When_TheWorkEnds()
    {
        await using var provider = TenancyServices.Build();
        var jobs = provider.GetRequiredService<CompanyJobScope>();
        IServiceProvider? used = null;

        await jobs.RunInCompanyAsync(Acme, (services, _) =>
        {
            used = services;
            return Task.CompletedTask;
        }, CancellationToken.None);

        Assert.That(() => used?.GetRequiredService<CompanyContext>(), Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public async Task Should_FailLoudly_When_TheCompanyListCannotBeRead()
    {
        await using var provider = TenancyServices.Build(connectionString: TenancyServices.Refused);
        var jobs = provider.GetRequiredService<CompanyJobScope>();

        Assert.CatchAsync<Exception>(() => jobs.ForEachCompanyAsync((_, _) => Task.CompletedTask, CancellationToken.None),
            "no company list is a failed run, never a run over zero companies");
    }
}
