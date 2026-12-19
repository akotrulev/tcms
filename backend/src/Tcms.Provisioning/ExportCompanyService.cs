using System.Data;
using System.Diagnostics;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Provisioning;

/// <summary>
/// Walks one company's data into a single archive — the Java <c>ExportCompanyService</c>. Runs in the scope of the company
/// it exports, which its caller opens.
/// </summary>
/// <remarks>
/// <para>One read-only REPEATABLE READ transaction: under READ COMMITTED a run finishing partway through the walk would
/// export a result whose execution is not in the archive, and nobody would know until an import.</para>
/// <para>A short archive has no symptom: with the company lost, every policed read answers zero rows, and so does any
/// count that would check it. Hence the refusals — the scope's company, <c>app.current_company</c> at the first statement
/// and at the last, and five tables a company with a project has rows in. A company with no project yet has no
/// <c>case_status</c> and is refused too, as the Java refuses it (plan 026 D51).</para>
/// </remarks>
internal sealed partial class ExportCompanyService(
    TcmsDbContext db, ICompanyContext companyContext, ExportBlobs blobs, TimeProvider time, ILogger<ExportCompanyService> logger)
{
    private const int FormatVersion = 1;

    private static readonly IReadOnlyList<string> SentinelTables =
        ["case_status", "classification_dimension", "company_membership", "key_sequence", "role_assignment"];

    /// <summary>
    /// Writes <paramref name="company"/>'s data to <paramref name="archivePath"/>, through <c>&lt;path&gt;.partial</c> and a
    /// rename as the last act: a file at the path is a file whose walk finished, and a failure leaves neither.
    /// </summary>
    /// <exception cref="CompanyContextMissingException">The scope has no company.</exception>
    /// <exception cref="ExportRefusedException">The archive would look complete and not be.</exception>
    public async Task<ExportCompanyResult> ExportAsync(Company company, string archivePath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(company);
        var active = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        if (active != company.Id)
        {
            throw new ExportRefusedException(
                $"The active company context is {active} but the export was asked for {company.Id}. Refusing: the walk would "
                + "read the WRONG company's rows into an archive labelled with this one's slug.");
        }

        Activity.Current?.SetTag(TelemetryAttributes.CompanyId, company.Id);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        await db.Database.ExecuteSqlAsync($"SET TRANSACTION READ ONLY", cancellationToken);
        var reader = new ExportReader((NpgsqlConnection)db.Database.GetDbConnection(), company.Id);
        RequireCompany(await reader.CurrentCompanyAsync(cancellationToken), company.Id, "at the start of the walk");
        var walked = ExportTables.Walked(
            await reader.TablesAsync(cancellationToken), await reader.CompanyOwnedTablesAsync(cancellationToken));
        var sentinels = await CountSentinelsAsync(reader, company.Id, cancellationToken);

        if (Path.GetDirectoryName(archivePath) is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
        }

        var partial = $"{archivePath}.partial";
        try
        {
            var manifest = await WriteAsync(partial, reader, company, walked, sentinels, cancellationToken);
            File.Move(partial, archivePath, overwrite: true);
            var result = ResultOf(manifest, archivePath);
            Exported(company.Id, result.Tables, result.Rows, result.Files, result.Missing.Count, result.Orphans);
            return result;
        }
        finally
        {
            File.Delete(partial);
        }
    }

    /// <summary>Refuses a session whose <c>app.current_company</c> is not <paramref name="companyId"/>.</summary>
    internal static void RequireCompany(string? actual, Guid companyId, string when)
    {
        if (actual != companyId.ToString())
        {
            throw new ExportRefusedException(
                $"app.current_company is '{actual}' {when}, not {companyId}. Every row-level-security policy therefore reads "
                + "zero rows, and the walk would produce an archive that opens, parses and is empty. Refusing.");
        }
    }

    internal static string ReadmeOf(Company company) =>
        $"""
        TCMS company export — {company.DisplayName} ({company.Slug})

        tables/   one JSON-lines file per exported table, one row per line, produced by
                  Postgres itself with to_jsonb(). NULL and empty string are distinct, and
                  the JSONB columns nest.
        blobs/    the files those rows name, at their storage key verbatim, under a prefix
                  per storage root. An attachment's ORIGINAL FILENAME is not a path here —
                  it is client-supplied and duplicated across executions. Join
                  tables/attachment.jsonl on storage_key to recover it.
        manifest.json
                  row counts, a SHA-256 per table file, every redacted column, every table
                  left out with the reason, and "complete": whether every row's bytes were
                  found.

        Deliberately absent: password hashes, API-token digests, invitation digests,
        notification-channel secrets, and identity-provider client secrets and bind
        passwords. manifest.json lists each one.

        This is an export, not a restore format. Check manifest.schemaVersion against the
        schema you intend to read it into before believing any of it.

        """;

    private async Task<ExportManifest> WriteAsync(
        string path,
        ExportReader reader,
        Company company,
        IReadOnlyList<string> walked,
        IReadOnlyDictionary<string, long> sentinels,
        CancellationToken cancellationToken)
    {
        var exportedAt = time.GetUtcNow();
        await using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous);
        await using var archive = await ExportArchiveWriter.CreateAsync(file, exportedAt, cancellationToken);
        var keys = await reader.PrimaryKeysAsync(cancellationToken);
        var tables = new List<ExportManifest.TableEntry>();
        foreach (var table in walked)
        {
            var dropped = ExportRedactions.DroppedFrom(table);
            var rows = reader.RowsAsync(table, keys[table], dropped, cancellationToken);
            tables.Add(await archive.WriteTableAsync(table, rows, dropped, cancellationToken));
        }

        var refs = await reader.BlobRefsAsync(cancellationToken);
        var written = await blobs.WriteAsync(archive, refs, cancellationToken);
        RequireCompany(await reader.CurrentCompanyAsync(cancellationToken), company.Id, "at the end of the walk");
        var manifest = new ExportManifest(
            FormatVersion,
            UtcInstantJsonConverter.Format(exportedAt.AddTicks(-(exportedAt.Ticks % TimeSpan.TicksPerSecond))),
            $"{await reader.SchemaVersionAsync(cancellationToken)}",
            new ExportManifest.CompanyRef(company.Id.ToString(), company.Slug, company.DisplayName, company.Status),
            tables,
            ExportTables.Excluded.Select(table => new ExportManifest.ExcludedTable(table.Key, table.Value)).ToList(),
            written.Roots,
            written.Missing,
            blobs.Orphans(company.Id, refs),
            sentinels,
            "no writer in this build",
            written.Missing.Count == 0);
        await archive.WriteAsync("README.txt", Encoding.UTF8.GetBytes(ReadmeOf(company)), cancellationToken);
        await archive.WriteAsync("manifest.json", manifest.ToJson(), cancellationToken);
        return manifest;
    }

    private static async Task<IReadOnlyDictionary<string, long>> CountSentinelsAsync(
        ExportReader reader, Guid companyId, CancellationToken cancellationToken)
    {
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var table in SentinelTables)
        {
            var count = await reader.CountAsync(table, cancellationToken);
            if (count == 0)
            {
                throw new ExportRefusedException(
                    $"The sentinel table '{table}' is empty for company {companyId}. Every provisioned company has rows in all of "
                    + $"{string.Join(", ", SentinelTables)}, so either the company context is not open (and every policed read is "
                    + "silently returning zero rows), or this company was never fully provisioned. Refusing rather than writing an "
                    + "archive that looks complete.");
            }

            counts[table] = count;
        }

        return counts;
    }

    private static ExportCompanyResult ResultOf(ExportManifest manifest, string archivePath) =>
        new(
            archivePath,
            new FileInfo(archivePath).Length,
            manifest.Tables.Count,
            manifest.Tables.Sum(table => table.Rows),
            manifest.Blobs.Values.Sum(root => root.Files),
            manifest.MissingBlobs,
            manifest.OrphanBlobs.Count);

    [LoggerMessage(Level = LogLevel.Information, Message =
        "Exported company {CompanyId}: {Tables} tables, {Rows} rows, {Files} files, {Missing} missing, {Orphans} unreferenced")]
    private partial void Exported(Guid companyId, int tables, long rows, int files, int missing, int orphans);
}
