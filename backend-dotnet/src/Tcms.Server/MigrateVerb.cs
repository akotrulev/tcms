using Microsoft.Extensions.Options;
using Tcms.Tenancy.Persistence;

namespace Tcms.Server;

/// <summary>
/// <c>Tcms.Server migrate</c>: applies the schema as <c>tcms_owner</c> (plan 025 D5). Reads its own
/// configuration as the web host would — <c>appsettings*.json</c>, the environment, then the verb's
/// arguments (<c>--ConnectionStrings:Owner=…</c>) — because verbs run before the host is built.
/// </summary>
public sealed class MigrateVerb(TextWriter error)
{
    public const string Name = "migrate";

    /// <summary>The owner connection string is missing or malformed; nothing was run.</summary>
    public const int ConfigurationExitCode = 2;

    /// <summary>A script failed; it and everything after it were rolled back or never run.</summary>
    public const int FailedExitCode = 1;

    /// <summary>Where the build copies <c>db/migrations/</c>.</summary>
    public static string ScriptsDirectory => Path.Combine(AppContext.BaseDirectory, "db", "migrations");

    public async Task<int> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = [.. arguments],
            ContentRootPath = AppContext.BaseDirectory,
        });
        var connectionStrings = builder.Configuration.GetSection(TcmsConnectionStrings.SectionName).Get<TcmsConnectionStrings>()
            ?? new TcmsConnectionStrings();
        var validation = ConnectionStringValidator.Owner.Validate(Options.DefaultName, connectionStrings);
        if (validation.Failed)
        {
            await error.WriteLineAsync(validation.FailureMessage);
            return ConfigurationExitCode;
        }

        using var host = builder.Build();
        var migrator = new TcmsMigrator(
            connectionStrings.Owner, ScriptsDirectory, host.Services.GetRequiredService<ILoggerFactory>());
        var result = migrator.Run(cancellationToken);
        return result.Successful ? 0 : FailedExitCode;
    }
}
