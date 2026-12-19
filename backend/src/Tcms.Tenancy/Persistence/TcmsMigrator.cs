using System.Text;
using DbUp;
using DbUp.Engine;
using Microsoft.Extensions.Logging;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Applies <c>db/migrations/V&lt;n&gt;__*.sql</c> — the Java Flyway files, byte for byte — in version
/// order, one transaction per script, journaled in <c>schema_versions</c> (plan 025 D5). Runs as
/// <c>tcms_owner</c> from the <c>migrate</c> verb, the integration harness and the scaffolder; the web
/// host never migrates.
/// </summary>
public sealed class TcmsMigrator(string ownerConnectionString, string scriptsDirectory, ILoggerFactory loggerFactory)
{
    public const string JournalTable = "schema_versions";

    /// <summary>Applies every script the journal does not already hold.</summary>
    /// <remarks>DbUp is synchronous: cancellation is honoured before the first script, not inside one.</remarks>
    public DatabaseUpgradeResult Run(CancellationToken cancellationToken)
    {
        var scripts = LoadScripts(scriptsDirectory);
        cancellationToken.ThrowIfCancellationRequested();
        return DeployChanges.To
            .PostgresqlDatabase(ownerConnectionString)
            .WithScripts(scripts)
            .WithScriptNameComparer(MigrationScriptOrder.Instance)
            .JournalToPostgresqlTable("public", JournalTable)
            .WithTransactionPerScript()
            .WithVariablesDisabled()
            .LogTo(loggerFactory)
            .Build()
            .PerformUpgrade();
    }

    /// <summary>The scripts in <paramref name="directory"/>, in version order.</summary>
    /// <exception cref="FormatException">A <c>.sql</c> file is not named <c>V&lt;n&gt;__*.sql</c>.</exception>
    /// <exception cref="InvalidOperationException">Two scripts share a version.</exception>
    public static IReadOnlyList<SqlScript> LoadScripts(string directory)
    {
        var files = Directory.EnumerateFiles(directory, "*.sql")
            .Select(path => (Version: MigrationScriptOrder.VersionOf(Path.GetFileName(path)), Path: path))
            .ToList();
        var shared = files.GroupBy(file => file.Version).FirstOrDefault(version => version.Count() > 1);
        if (shared is not null)
        {
            throw new InvalidOperationException(
                $"Two migrations share version {shared.Key}: {string.Join(", ", shared.Select(file => Path.GetFileName(file.Path)).Order(StringComparer.Ordinal))}.");
        }

        return files
            .OrderBy(file => file.Version)
            .Select(file => new SqlScript(Path.GetFileName(file.Path), File.ReadAllText(file.Path, Encoding.UTF8)))
            .ToList();
    }
}
