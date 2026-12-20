using Tcms.Tenancy.Persistence;

namespace Tcms.Server;

/// <summary><c>Tcms.Server migrate</c>: applies the schema as <c>tcms_owner</c> (plan 025 D5).</summary>
public sealed class MigrateVerb(TextWriter error)
{
    public const string Name = "migrate";

    /// <summary>The owner connection string is missing or malformed; nothing was run.</summary>
    public const int ConfigurationExitCode = VerbHost.ConfigurationExitCode;

    /// <summary>A script failed; it and everything after it were rolled back or never run.</summary>
    public const int FailedExitCode = 1;

    /// <summary>Where the build copies <c>db/migrations/</c>.</summary>
    public static string ScriptsDirectory => Path.Combine(AppContext.BaseDirectory, "db", "migrations");

    public async Task<int> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var builder = VerbHost.CreateBuilder(arguments);
        if (await VerbHost.OwnerConnectionAsync(builder, error) is not { } owner)
        {
            return ConfigurationExitCode;
        }

        using var host = builder.Build();
        var migrator = new TcmsMigrator(owner, ScriptsDirectory, host.Services.GetRequiredService<ILoggerFactory>());
        var result = migrator.Run(cancellationToken);
        return result.Successful ? 0 : FailedExitCode;
    }
}
