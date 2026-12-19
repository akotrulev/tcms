using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.IntegrationTests.Harness.Clients;
using Tcms.Tracker.Imports;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The import tests' fixture, the Java <c>ImportTestBase</c> (plan 030 Q3): a host of its own with every
/// <see cref="IImportSource"/> removed and the one <see cref="FakeImportSource"/> registered, so no test can reach a real
/// source (D4). <c>DotnetOnly</c>: the Java in compose has no fake.
/// </summary>
public abstract class ImportFixture : DotnetOnlyTest
{
    private TcmsAppFactory? host;
    private ApiClient? api;

    protected FakeImportSource Source { get; } = new();

    protected TcmsAppFactory Host => host ?? throw NotStarted();

    protected ApiClient Api => api ?? throw NotStarted();

    protected ImportProbe Rows => new(Postgres.OwnerConnectionString);

    protected TrackerProbe TrackerRows => new(Postgres.OwnerConnectionString);

    protected CompanySnapshot Snapshots => new(Postgres.SuperuserConnectionString);

    [OneTimeSetUp]
    public void StartTheHostOverTheFake()
    {
        host = new TcmsAppFactory(
            Postgres.AppConnectionStringPooled,
            builder => builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IImportSource>();
                services.AddSingleton<IImportSource>(Source);
            }));
        host.Start();
    }

    [OneTimeTearDown]
    public async Task StopTheHostOverTheFake()
    {
        if (host is not null)
        {
            await host.DisposeAsync();
        }
    }

    [SetUp]
    public void ResetTheFakeAndOpenTheClient()
    {
        Source.Reset();
        api = ApiClient.ForHost(Host);
    }

    [TearDown]
    public void CloseTheImportClient() => api?.Dispose();

    /// <summary>
    /// A company of this test's own, its project <paramref name="key"/> with the project defaults, and one member holding
    /// <paramref name="roleId"/> on it.
    /// </summary>
    protected async Task<ImportWorld> SeedImportProjectAsync(string key, string name, string displayName, Guid roleId)
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, key, name, Cancellation);
        var user = await Seed.TrackerMemberAsync(company, displayName, roleId, [project], Cancellation);
        return new ImportWorld(company, project, user, await SessionAsync(user, company));
    }

    /// <summary>A session for <paramref name="userId"/> signed by this fixture's host.</summary>
    protected async Task<string> SessionAsync(Guid userId, Guid companyId)
    {
        var version = await new IdentityProbe(Postgres.OwnerConnectionString).PermissionVersionAsync(userId, Cancellation);
        return Host.SessionFor(userId, companyId, version, Ids.NewId());
    }

    /// <summary>The fake holds <c>PROJ</c>, "Northwind Storefront", with <paramref name="issues"/> issues.</summary>
    protected void HoldTheStorefront(int issues) =>
        Source.Holding(new SourceProject("PROJ", "Northwind Storefront", issues), SourceSnapshots.Of("PROJ", issues));

    private static InvalidOperationException NotStarted() =>
        new("The fixture's host has not started; StartTheHostOverTheFake has not run.");
}
