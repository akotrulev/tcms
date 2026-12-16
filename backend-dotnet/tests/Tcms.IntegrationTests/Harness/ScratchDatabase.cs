using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Tcms.Server;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A database of the run's container that a test migrates step by step with the product's own
/// <see cref="TcmsMigrator"/>, as <c>tcms_owner</c>: up to a version, then the rest. Dropped on dispose.
/// </summary>
public sealed class ScratchDatabase(
    string name, string ownerConnectionString, string superuserConnectionString, string maintenanceConnectionString)
    : IAsyncDisposable
{
    /// <summary>Ground truth on this database, past every policy.</summary>
    public string SuperuserConnectionString => superuserConnectionString;

    /// <summary>Applies the migrations up to and including <c>V<paramref name="version"/></c>, journaled as the full run would.</summary>
    public void MigrateTo(int version, CancellationToken cancellationToken)
    {
        var upTo = Directory.CreateTempSubdirectory("tcms-migrations-");
        foreach (var script in Directory.EnumerateFiles(MigrateVerb.ScriptsDirectory, "*.sql")
                     .Where(path => MigrationScriptOrder.VersionOf(Path.GetFileName(path)) <= version))
        {
            File.Copy(script, Path.Combine(upTo.FullName, Path.GetFileName(script)));
        }

        Run(upTo.FullName, cancellationToken);
        upTo.Delete(recursive: true);
    }

    /// <summary>Applies every migration not yet journaled.</summary>
    public void MigrateToLatest(CancellationToken cancellationToken) => Run(MigrateVerb.ScriptsDirectory, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await using var connection = new NpgsqlConnection(maintenanceConnectionString);
        await connection.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE \"{name}\" WITH (FORCE)", connection);
        await drop.ExecuteNonQueryAsync();
    }

    private void Run(string scriptsDirectory, CancellationToken cancellationToken)
    {
        var result = new TcmsMigrator(ownerConnectionString, scriptsDirectory, NullLoggerFactory.Instance).Run(cancellationToken);
        if (!result.Successful)
        {
            throw new InvalidOperationException(
                $"The migrator failed on {result.ErrorScript?.Name ?? "an unnamed script"} in {name}.", result.Error);
        }
    }
}
