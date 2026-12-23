using Microsoft.Extensions.Logging.Abstractions;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A database and a host over it. The run's own is created once by <see cref="Tcms.IntegrationTests.SuiteSetup"/>: one
/// Postgres 17 and one host over its <c>tcms</c>. A fixture marked <see cref="OwnDatabaseAttribute"/> holds another, over
/// a copy of the migrated database (<see cref="DatabasePool"/>). Fixtures read it; nothing writes it afterwards.
/// </summary>
public sealed class IntegrationSuite : IAsyncDisposable
{
    private IntegrationSuite(PostgresFixture postgres, TcmsAppFactory app)
    {
        Postgres = postgres;
        App = app;
    }

    public Target Target { get; } = new();

    /// <summary>The database.</summary>
    public PostgresFixture Postgres { get; }

    /// <summary>The host as <c>tcms_app</c>.</summary>
    public TcmsAppFactory App { get; }

    /// <summary>The database as <c>tcms_owner</c>, for <see cref="Seed"/>.</summary>
    public string OwnerConnectionString => Postgres.OwnerConnectionString;

    /// <summary>The database as its superuser: ground truth past every policy, never the subject of a test.</summary>
    public string SuperuserConnectionString => Postgres.SuperuserConnectionString;

    /// <summary>The key the host signs sessions with (plan 025 D30).</summary>
    public string SessionSigningKey() => App.SessionSigningKey;

    /// <summary>The key the host seals identity-provider secrets with (plan 026 Q2).</summary>
    public string ProviderSecretKey() => App.ProviderSecretKey;

    /// <summary>The host's fake clock.</summary>
    public DateTimeOffset Now() => App.Time.GetUtcNow();

    public static async Task<IntegrationSuite> StartAsync(CancellationToken cancellationToken)
    {
        var postgres = await PostgresFixture.StartAsync(NullLoggerFactory.Instance, cancellationToken);
        await postgres.SnapshotTemplateAsync(cancellationToken);
        return StartOn(postgres);
    }

    /// <summary>A host over <paramref name="postgres"/>, started.</summary>
    public static IntegrationSuite StartOn(PostgresFixture postgres)
    {
        ArgumentNullException.ThrowIfNull(postgres);
        var app = new TcmsAppFactory(postgres.AppConnectionStringPooled);
        app.Start();
        return new IntegrationSuite(postgres, app);
    }

    /// <summary>Stops the run: its host, then the container, which holds every database.</summary>
    public async ValueTask DisposeAsync()
    {
        await App.DisposeAsync();
        await Postgres.DisposeAsync();
    }
}
