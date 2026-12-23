using System.Security.Cryptography;
using DotNet.Testcontainers.Builders;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Server;
using Tcms.Tenancy.Persistence;
using Testcontainers.PostgreSql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One <c>postgres:17</c> for the whole run, arranged as the deployment is: the container's superuser runs
/// <c>deploy/postgres/initdb/10-tcms-roles.sql</c> through the image's initdb hook — creating
/// <c>tcms_owner</c>, <c>tcms_app</c> and the <c>tcms</c> database — and only then does
/// <see cref="TcmsMigrator"/> apply <c>db/migrations</c> as <c>tcms_owner</c>.
/// </summary>
/// <remarks>
/// The order is the point (the Java <c>IntegrationTestBase</c>'s "why three roles"): a superuser bypasses
/// RLS unconditionally, so a suite that migrated, or connected the app, as one would pass every isolation
/// test for the wrong reason. The superuser answers ground-truth questions only. Passwords are random per
/// run and never printed.
/// </remarks>
public sealed class PostgresFixture : IAsyncDisposable
{
    public const string Database = "tcms";
    public const string OwnerRole = "tcms_owner";
    public const string AppRole = "tcms_app";
    public const string SuperuserRole = "postgres";

    private const string RoleScriptInContainer = "/docker-entrypoint-initdb.d/10-tcms-roles.sql";

    /// <summary>The migrated database nobody connects to, which <see cref="CloneAsync"/> copies.</summary>
    private const string TemplateDatabase = "tcms_template";

    private readonly PostgreSqlContainer container;
    private readonly string superuserPassword;
    private readonly string ownerPassword;
    private readonly string appPassword;
    private readonly string database;

    private PostgresFixture(
        PostgreSqlContainer container, string superuserPassword, string ownerPassword, string appPassword, string database)
    {
        this.container = container;
        this.database = database;
        this.superuserPassword = superuserPassword;
        this.ownerPassword = ownerPassword;
        this.appPassword = appPassword;
    }

    /// <summary>The container's superuser, on <c>tcms</c>. Past every policy: ground truth only.</summary>
    public string SuperuserConnectionString => ConnectionString(SuperuserRole, superuserPassword, pooling: false);

    /// <summary>The schema owner. Owns every table and is still policed by <c>FORCE ROW LEVEL SECURITY</c>.</summary>
    public string OwnerConnectionString => ConnectionString(OwnerRole, ownerPassword, pooling: false);

    /// <summary>The application role, unpooled: every open is a new session with nothing set on it.</summary>
    public string AppConnectionString => ConnectionString(AppRole, appPassword, pooling: false);

    /// <summary>The application role through Npgsql's pool, as the host is deployed.</summary>
    public string AppConnectionStringPooled => ConnectionString(AppRole, appPassword, pooling: true);

    /// <summary>The application role through a pool of exactly one physical connection.</summary>
    public string AppSinglePooledConnectionString =>
        new NpgsqlConnectionStringBuilder(ConnectionString(AppRole, appPassword, pooling: true)) { MaxPoolSize = 1 }.ConnectionString;

    public static async Task<PostgresFixture> StartAsync(ILoggerFactory loggerFactory, CancellationToken cancellationToken)
    {
        var superuserPassword = RandomPassword();
        var ownerPassword = RandomPassword();
        var appPassword = RandomPassword();
        var roleScript = Path.Combine(AppContext.BaseDirectory, "db", "initdb", "10-tcms-roles.sql");
        var container = new PostgreSqlBuilder("postgres:17")
            .WithDatabase(SuperuserRole)
            .WithUsername(SuperuserRole)
            .WithPassword(superuserPassword)
            .WithEnvironment("TCMS_OWNER_PASSWORD", ownerPassword)
            .WithEnvironment("TCMS_APP_PASSWORD", appPassword)
            .WithResourceMapping(await File.ReadAllBytesAsync(roleScript, cancellationToken), FilePath.Of(RoleScriptInContainer))
            // The run's host, one database and host per fixture that has its own, and the hosts their tests build each
            // keep a pool: the image's limit of 100 sessions is the deployment's, not this run's.
            .WithCommand("-c", "max_connections=500")
            .Build();
        await container.StartAsync(cancellationToken);

        var fixture = new PostgresFixture(container, superuserPassword, ownerPassword, appPassword, Database);
        var result = new TcmsMigrator(fixture.OwnerConnectionString, MigrateVerb.ScriptsDirectory, loggerFactory)
            .Run(cancellationToken);
        if (!result.Successful)
        {
            await container.DisposeAsync();
            throw new InvalidOperationException(
                $"The migrator failed on {result.ErrorScript?.Name ?? "an unnamed script"}.", result.Error);
        }

        return fixture;
    }

    /// <summary>Stops the container. A clone shares it and is not disposed.</summary>
    public ValueTask DisposeAsync() => container.DisposeAsync();

    /// <summary>
    /// Keeps a copy of <c>tcms</c> as it is now, for <see cref="CloneAsync"/>. Called once, straight after the migrator
    /// and before any host connects: Postgres copies only a database nobody is connected to.
    /// </summary>
    public async Task SnapshotTemplateAsync(CancellationToken cancellationToken) =>
        await RunAsSuperuserAsync($"CREATE DATABASE {TemplateDatabase} TEMPLATE {Database} OWNER {OwnerRole}", cancellationToken);

    /// <summary>
    /// A new database named <paramref name="name"/> in this container, holding what <c>tcms</c> held when the snapshot
    /// was taken. The copy carries every object, grant and default privilege inside the database; the grants on the
    /// database itself are not copied, so they are made again as <c>10-tcms-roles.sql</c> makes them for <c>tcms</c>.
    /// </summary>
    public async Task<PostgresFixture> CloneAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        await RunAsSuperuserAsync($"CREATE DATABASE \"{name}\" TEMPLATE {TemplateDatabase} OWNER {OwnerRole}", cancellationToken);
        await RunAsSuperuserAsync(
            $"""
             REVOKE ALL ON DATABASE "{name}" FROM PUBLIC;
             GRANT CONNECT ON DATABASE "{name}" TO {AppRole}, tcms_gateway
             """,
            cancellationToken);
        return new PostgresFixture(container, superuserPassword, ownerPassword, appPassword, name);
    }

    /// <summary>
    /// A new, empty database in this container, owned by <c>tcms_owner</c> as <c>tcms</c> is — for a test that
    /// must migrate part of the way, which the run's fully migrated <c>tcms</c> cannot show.
    /// </summary>
    public async Task<ScratchDatabase> CreateScratchDatabaseAsync(string name, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        await RunAsSuperuserAsync($"CREATE DATABASE \"{name}\" OWNER {OwnerRole}", cancellationToken);

        return new ScratchDatabase(
            name,
            ConnectionString(OwnerRole, ownerPassword, pooling: false, name),
            ConnectionString(SuperuserRole, superuserPassword, pooling: false, name),
            ConnectionString(SuperuserRole, superuserPassword, pooling: false, SuperuserRole));
    }

    private static string RandomPassword() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24));

    private async Task RunAsSuperuserAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(
            ConnectionString(SuperuserRole, superuserPassword, pooling: false, SuperuserRole));
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private string ConnectionString(string role, string password, bool pooling, string? on = null) =>
        new NpgsqlConnectionStringBuilder
        {
            Host = container.Hostname,
            Port = container.GetMappedPublicPort(PostgreSqlBuilder.PostgreSqlPort),
            Database = on ?? database,
            Username = role,
            Password = password,
            Pooling = pooling,
        }.ConnectionString;
}
