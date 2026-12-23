using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The base of the fixtures that reach into the host: <c>TcmsDbContext</c>, the company interceptor, its DI scopes,
/// over the run's Postgres: the run's database, or the fixture's own under <see cref="OwnDatabaseAttribute"/>.
/// </summary>
public abstract class InProcessTest : ILeasesDatabase
{
    private readonly DatabaseLease lease = new();
    private PostgresFixture? postgres;
    private TcmsAppFactory? app;

    DatabaseLease ILeasesDatabase.Lease => lease;

    /// <summary>Fresh UUIDv7 ids for rows a test means to exist nowhere.</summary>
    protected static IIdGenerator Ids { get; } = new UuidV7IdGenerator(TimeProvider.System);

    protected static CancellationToken Cancellation => TestContext.CurrentContext.CancellationToken;

    protected PostgresFixture Postgres => postgres ?? throw NotBound();

    /// <summary>The run's host, connected as <c>tcms_app</c>.</summary>
    protected TcmsAppFactory App => app ?? throw NotBound();

    protected Seed Seed => new(Postgres.OwnerConnectionString, Ids);

    protected DbConnectionFactory Connections => new(Postgres);

    protected TenancyProbe Probe => new(Connections);

    /// <summary>Company scopes of the run's host.</summary>
    protected TenancyScopes Scopes => ScopesOf(App);

    [OneTimeSetUp]
    public async Task BindToTheHost()
    {
        await lease.TakeForAsync(this, Cancellation);
        var suite = SuiteSetup.Current;
        postgres = suite.Postgres;
        app = suite.App;
    }

    /// <summary>After every derived one-time teardown: NUnit runs a base class's last.</summary>
    [OneTimeTearDown]
    public void GiveTheDatabaseBack() => lease.GiveBack();

    protected static TenancyScopes ScopesOf(TcmsAppFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return new TenancyScopes(factory.Services.GetRequiredService<IServiceScopeFactory>());
    }

    private static InvalidOperationException NotBound() =>
        new("The fixture is not bound to the host; BindToTheHost has not run.");
}
