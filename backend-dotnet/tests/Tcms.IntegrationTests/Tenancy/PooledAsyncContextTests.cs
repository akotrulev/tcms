using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// A pooled connection never carries the previous scope's company into the next.
/// Ported from <c>backend/src/test/java/com/tcms/tenancy/PooledAsyncContextTest.java</c>.
/// </summary>
/// <remarks>
/// The Java guarded the reused resource it had — pooled threads, under a task decorator. The .NET company
/// context lives in the DI scope and dies with it, so the reused resource is the physical connection: the
/// interceptor sets the company on every open and Npgsql's pool reset clears it on return. This fixture runs
/// its own host on a pool of exactly one connection (<c>Maximum Pool Size=1</c>), so every scope after the
/// first is guaranteed the first scope's backend — checked by <c>pg_backend_pid()</c>, not assumed.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class PooledAsyncContextTests : DotnetOnlyTest
{
    private TcmsAppFactory? onePooledConnection;
    private Guid acme;
    private Guid globex;
    private Guid[] events = [];

    private TenancyScopes PooledScopes => ScopesOf(onePooledConnection!);

    [OneTimeSetUp]
    public void StartAHostWithOnePooledConnection()
    {
        onePooledConnection = new TcmsAppFactory(Postgres.AppSinglePooledConnectionString);
        onePooledConnection.Start();
    }

    [OneTimeTearDown]
    public async Task StopTheHostWithOnePooledConnection()
    {
        await onePooledConnection!.DisposeAsync();
    }

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        acme = await Seed.CompanyAsync(Cancellation);
        globex = await Seed.CompanyAsync(Cancellation);
        events = [await Seed.AuditEventAsync(acme, "acme", Cancellation), await Seed.AuditEventAsync(globex, "globex", Cancellation)];
    }

    [Test]
    public async Task Should_CarryTheNextScopesCompany_When_ItGetsThePreviousScopesConnection()
    {
        var first = await PooledScopes.InCompanyAsync(acme, AuditEventReader.SessionAsync);
        var second = await PooledScopes.InCompanyAsync(globex, AuditEventReader.SessionAsync);
        var secondSees = await PooledScopes.InCompanyAsync(globex, db => AuditEventReader.MarkersAsync(db, events));

        Assert.Multiple(() =>
        {
            Assert.That(second.BackendPid, Is.EqualTo(first.BackendPid), "the pool of one handed back the same connection");
            Assert.That(second.Company, Is.EqualTo(globex.ToString("D")), "the second scope's own company");
            Assert.That(secondSees, Is.EqualTo(new[] { "globex" }), "and only its rows");
        });
    }

    [Test]
    public async Task Should_CarryNoCompany_When_AnInstanceScopeGetsACompanyScopesConnection()
    {
        var first = await PooledScopes.InCompanyAsync(acme, AuditEventReader.SessionAsync);
        var instance = await PooledScopes.InInstanceAsync(AuditEventReader.SessionAsync);
        var instanceSees = await PooledScopes.InInstanceAsync(db => AuditEventReader.MarkersPastTheFilterAsync(db, events));

        Assert.Multiple(() =>
        {
            Assert.That(instance.BackendPid, Is.EqualTo(first.BackendPid), "the pool of one handed back the same connection");
            Assert.That(instance.Company, Is.Empty, $"company {acme} stayed on the connection");
            Assert.That(instanceSees, Is.Empty, "the policy alone sees none of the previous company's rows");
        });
    }

    [Test]
    public async Task Should_Throw_When_AScopeWithNoCompanyGetsACompanyScopesConnection()
    {
        await PooledScopes.InCompanyAsync(acme, AuditEventReader.SessionAsync);

        Assert.ThrowsAsync<CompanyContextMissingException>(() => PooledScopes.UnsetAsync(db => AuditEventReader.MarkersAsync(db, events)));
    }

    [Test]
    public async Task Should_CarryNoCompany_When_ARawDataSourceConnectionFollowsACompanyScope()
    {
        var first = await PooledScopes.InCompanyAsync(acme, AuditEventReader.SessionAsync);
        await using var raw = await onePooledConnection!.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync(Cancellation);

        var after = await TenancyProbe.SessionAsync(raw, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(after.BackendPid, Is.EqualTo(first.BackendPid), "the pool of one handed back the same connection");
            Assert.That(after.Company, Is.Empty, "the pool reset cleared the company before the next borrower, who sets none");
        });
    }
}
