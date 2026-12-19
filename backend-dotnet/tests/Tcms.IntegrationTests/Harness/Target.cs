using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The run's target, read once from the environment (plan 025 D17):
/// <c>TCMS_TEST_TARGET</c> (<c>dotnet</c>, the default, or <c>java</c>), <c>TCMS_TEST_BASE_URL</c> (the
/// Java API, default <c>http://localhost:8080</c>) and <c>TCMS_TEST_OWNER_CONNECTION</c> (the Java stack's
/// database as <c>tcms_owner</c>, for seeding).
/// </summary>
/// <remarks>
/// With no <c>TCMS_TEST_OWNER_CONNECTION</c>, the Java owner connection is built from the values compose
/// itself reads — the repo root's <c>.env</c>, else <c>.env.example</c> (<c>DB_PORT</c>,
/// <c>DB_MIGRATION_PASSWORD</c>) — on localhost, so no credential is written into this suite.
/// </remarks>
public sealed class Target
{
    public const string TargetVariable = "TCMS_TEST_TARGET";
    public const string BaseUrlVariable = "TCMS_TEST_BASE_URL";
    public const string OwnerConnectionVariable = "TCMS_TEST_OWNER_CONNECTION";

    private const string DefaultBaseUrl = "http://localhost:8080";

    private Target(TargetBackend backend, Uri baseUrl)
    {
        Backend = backend;
        BaseUrl = baseUrl;
    }

    public TargetBackend Backend { get; }

    /// <summary>The Java API's origin. Unused for <see cref="TargetBackend.Dotnet"/>, which runs in process.</summary>
    public Uri BaseUrl { get; }

    public bool IsDotnet => Backend == TargetBackend.Dotnet;

    /// <summary>
    /// The name the backend reaches a test double on this machine by (plan 026 Q2): the in-process .NET host shares
    /// the loopback; the Java backend runs in a compose container, which reaches the host as
    /// <c>host.docker.internal</c>.
    /// </summary>
    public string HostSeenByTheBackend => IsDotnet ? "127.0.0.1" : "host.docker.internal";

    /// <summary>Where an in-process double listens so <see cref="HostSeenByTheBackend"/> reaches it.</summary>
    public System.Net.IPAddress DoubleListenAddress => IsDotnet ? System.Net.IPAddress.Loopback : System.Net.IPAddress.Any;

    public static Target FromEnvironment()
    {
        var backend = Environment.GetEnvironmentVariable(TargetVariable) switch
        {
            null or "" or "dotnet" => TargetBackend.Dotnet,
            "java" => TargetBackend.Java,
            var other => throw new InvalidOperationException(
                $"{TargetVariable}='{other}' is not a target. Use 'dotnet' (the default) or 'java'."),
        };
        var baseUrl = Environment.GetEnvironmentVariable(BaseUrlVariable) is { Length: > 0 } url ? url : DefaultBaseUrl;
        return new Target(backend, new Uri(baseUrl, UriKind.Absolute));
    }

    /// <summary>The Java stack's database as its superuser, on the owner connection's host: what reads past every policy.</summary>
    public static string JavaSuperuserConnectionString() =>
        new NpgsqlConnectionStringBuilder(JavaOwnerConnectionString())
        {
            Username = PostgresFixture.SuperuserRole,
            Password = ComposeEnvironment.Read().GetValueOrDefault("POSTGRES_SUPERUSER_PASSWORD")
                ?? throw new InvalidOperationException("POSTGRES_SUPERUSER_PASSWORD is in neither .env nor .env.example."),
        }.ConnectionString;

    /// <summary>The Java stack's database as <c>tcms_owner</c>. Read when asked, never at start.</summary>
    public static string JavaOwnerConnectionString()
    {
        if (Environment.GetEnvironmentVariable(OwnerConnectionVariable) is { Length: > 0 } configured)
        {
            return configured;
        }

        var compose = ComposeEnvironment.Read();
        return new NpgsqlConnectionStringBuilder
        {
            Host = "localhost",
            Port = int.Parse(compose.GetValueOrDefault("DB_PORT", "5432"), System.Globalization.CultureInfo.InvariantCulture),
            Database = "tcms",
            Username = "tcms_owner",
            Password = compose.GetValueOrDefault("DB_MIGRATION_PASSWORD")
                ?? throw new InvalidOperationException(
                    $"DB_MIGRATION_PASSWORD is in neither .env nor .env.example; set {OwnerConnectionVariable}."),
        }.ConnectionString;
    }
}
