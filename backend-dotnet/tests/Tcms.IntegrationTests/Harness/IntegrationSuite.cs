using Microsoft.Extensions.Logging.Abstractions;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The run's shared state, created once by <see cref="Tcms.IntegrationTests.SuiteSetup"/>: the target, and
/// for the .NET target one Postgres 17 and one host over it. Fixtures read it; nothing writes it afterwards.
/// </summary>
public sealed class IntegrationSuite : IAsyncDisposable
{
    private IntegrationSuite(Target target, PostgresFixture? postgres, TcmsAppFactory? app)
    {
        Target = target;
        Postgres = postgres;
        App = app;
    }

    public Target Target { get; }

    /// <summary>The run's database; null for the Java target.</summary>
    public PostgresFixture? Postgres { get; }

    /// <summary>The .NET host as <c>tcms_app</c>; null for the Java target.</summary>
    public TcmsAppFactory? App { get; }

    /// <summary>The target's database as <c>tcms_owner</c>, for <see cref="Seed"/>.</summary>
    public string OwnerConnectionString =>
        Postgres?.OwnerConnectionString ?? Target.JavaOwnerConnectionString();

    /// <summary>The target's database as its superuser: ground truth past every policy, never the subject of a test.</summary>
    public string SuperuserConnectionString =>
        Postgres?.SuperuserConnectionString ?? Target.JavaSuperuserConnectionString();

    /// <summary>
    /// The key the target signs sessions with: the .NET host's own, or the Java stack's <c>TCMS_JWT_SECRET</c> from
    /// what compose read (plan 025 D30). Read when asked, never at start.
    /// </summary>
    public string SessionSigningKey() =>
        App?.SessionSigningKey
        ?? ComposeEnvironment.Read().GetValueOrDefault("TCMS_JWT_SECRET")
        ?? throw new InvalidOperationException("TCMS_JWT_SECRET is in neither .env nor .env.example.");

    /// <summary>
    /// The key the target seals identity-provider secrets with (plan 026 Q2): the .NET host's own, or the Java stack's
    /// <c>TCMS_IDENTITY_SECRET_KEY</c> from what compose read. Read when asked, never at start.
    /// </summary>
    public string ProviderSecretKey() =>
        App?.ProviderSecretKey
        ?? ComposeEnvironment.Read().GetValueOrDefault("TCMS_IDENTITY_SECRET_KEY")
        ?? throw new InvalidOperationException("TCMS_IDENTITY_SECRET_KEY is in neither .env nor .env.example.");

    /// <summary>The target's clock: the .NET host's fake one, or the machine's for the Java stack.</summary>
    public DateTimeOffset Now() => App?.Time.GetUtcNow() ?? TimeProvider.System.GetUtcNow();

    public static async Task<IntegrationSuite> StartAsync(CancellationToken cancellationToken)
    {
        var target = Target.FromEnvironment();
        if (!target.IsDotnet)
        {
            return new IntegrationSuite(target, postgres: null, app: null);
        }

        var postgres = await PostgresFixture.StartAsync(NullLoggerFactory.Instance, cancellationToken);
        var app = new TcmsAppFactory(postgres.AppConnectionStringPooled);
        app.Start();
        return new IntegrationSuite(target, postgres, app);
    }

    public async ValueTask DisposeAsync()
    {
        if (App is not null)
        {
            await App.DisposeAsync();
        }

        if (Postgres is not null)
        {
            await Postgres.DisposeAsync();
        }
    }
}
