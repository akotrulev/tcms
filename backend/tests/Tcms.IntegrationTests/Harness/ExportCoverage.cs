using Npgsql;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The export's coverage, computed from the live catalogue against what an archive's manifest says it did (plan 026 Q7,
/// porting <c>ExportTablesTest</c> and <c>ExportRedactionSweepTest</c>). Every table is walked or excluded; every
/// column whose name suggests a credential is redacted, in an excluded table, or on <see cref="KeptOnPurpose"/>. The
/// questions come from <c>pg_tables</c>, <c>pg_policies</c> and <c>information_schema.columns</c> — never from a list
/// of today's tables or secrets — so a table or a secret column added later fails here without a line changing.
/// </summary>
/// <remarks>
/// The Java test read the product's own <c>ExportTables.EXCLUDED</c>, <c>ExportRedactions.DROPPED_COLUMNS</c> and
/// <c>DELIBERATELY_KEPT</c>. Through the verb the first two are the manifest's <c>excludedTables</c> and each table's
/// <c>redactedColumns</c>; the third never reaches the manifest, so its entries — the decisions that a suspect-looking
/// name is not a credential, each with the Java's reason — are written here (plan 026 D21). Superuser reads: these are
/// catalogue questions, and the ground-truth row counts must see past every policy.
/// </remarks>
public sealed class ExportCoverage(DbConnectionFactory connections)
{
    /// <summary>The Java <c>ExportRedactions.SUSPECT_NAME_FRAGMENTS</c>; <c>key</c> deliberately absent (sixty benign matches).</summary>
    public static readonly IReadOnlyList<string> SuspectNameFragments =
        ["hash", "secret", "password", "token", "credential", "encrypted", "nonce", "verifier", "salt", "cipher", "private_key"];

    /// <summary>The Java <c>ExportRedactions.DELIBERATELY_KEPT</c>: <c>table.column</c> exported on purpose, and why.</summary>
    public static readonly IReadOnlyDictionary<string, string> KeptOnPurpose = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["test_case_version.content_hash"] = "content address of the client's own case",
        ["suite_version.content_hash"] = "content address of the client's own suite",
        ["test_plan_version.content_hash"] = "content address of the client's own plan",
        ["doc_page_version.content_hash"] = "content address of the client's own page",
        ["tracker_identity.secret_hint"] = "four end-anchored characters: recognition, never a credential (V73's column comment)",
        ["api_token.token_prefix"] = "the displayed first characters, so a token can be named without being reproduced",
        ["notification_channel.secret_hint"] = "masked tail, designed to leave the table (V54's column comment)",
        ["audit_event.actor_token_id"] = "an api_token id: attribution, not a secret",
        ["test_execution.executed_by_token"] = "an api_token id",
        ["ai_proposal.created_token_id"] = "an api_token id",
        ["issue_case_suggestion.created_token_id"] = "an api_token id",
        ["runbook_revision.by_token"] = "a yes or no: whether an assistant or a script wrote the text",
        ["release_finding.by_token"] = "a yes or no: whether an assistant or a script recorded the finding",
        ["release_finding_note.by_token"] = "a yes or no: whether an assistant or a script wrote the note",
        ["refinement_proposal.created_token_id"] = "an api_token id",
        ["ai_job.input_tokens"] = "a count of model tokens spent, not a credential",
        ["ai_job.output_tokens"] = "a count of model tokens spent, not a credential",
        ["ai_job.server_agent_tokens_month"] = "the first day of the month a job's tokens count in",
        ["server_agent.monthly_token_budget"] = "a count of model tokens the project may spend a month",
        ["company.logo_storage_key"] = "a blob key, not a credential",
        ["attachment.storage_key"] = "a blob key: it is how the archive's bytes are found",
        ["report_artifact.storage_key"] = "a blob key",
        ["ingestion_job.raw_storage_key"] = "a blob key",
        ["ingestion_job.idempotency_key"] = "the CI caller's own de-duplication key",
        ["permission.key"] = "a permission name; the table is excluded anyway",
        ["project.key"] = "the client's own project key: it is in every URL they own",
    };

    /// <summary>Walked under their own filters, so no <c>WHERE company_id = ?</c> ground truth exists for them.</summary>
    public static readonly IReadOnlyList<string> OwnFilterTables = ["app_user", "company"];

    public Task<IReadOnlyList<string>> TablesAsync(CancellationToken cancellationToken) =>
        StringsAsync("SELECT tablename FROM pg_tables WHERE schemaname = 'public' ORDER BY tablename", cancellationToken);

    /// <summary>The tables carrying a <c>company_isolation</c> policy.</summary>
    public Task<IReadOnlyList<string>> PoliciedTablesAsync(CancellationToken cancellationToken) =>
        StringsAsync(
            "SELECT tablename FROM pg_policies WHERE schemaname = 'public' AND policyname = 'company_isolation' ORDER BY tablename",
            cancellationToken);

    /// <summary>Every <c>table.column</c> of an ordinary table in <c>public</c>.</summary>
    public Task<IReadOnlyList<string>> ColumnsAsync(CancellationToken cancellationToken) =>
        StringsAsync(
            """
            SELECT c.table_name || '.' || c.column_name
              FROM information_schema.columns c
              JOIN pg_tables t ON t.schemaname = c.table_schema AND t.tablename = c.table_name
             WHERE c.table_schema = 'public'
             ORDER BY c.table_name, c.column_name
            """,
            cancellationToken);

    public static IReadOnlyList<string> Walked(ExportManifestDto manifest) =>
        Manifest(manifest).Tables.Select(table => table.Name).ToList();

    public static IReadOnlyList<string> Excluded(ExportManifestDto manifest) =>
        Manifest(manifest).ExcludedTables.Select(table => table.Name).ToList();

    public static IReadOnlyList<string> RedactedFrom(ExportManifestDto manifest, string table) =>
        Manifest(manifest).Tables.FirstOrDefault(entry => entry.Name == table)?.RedactedColumns
        ?? throw new AssertionException($"the manifest walks no table {table}");

    public static string? ExclusionReason(ExportManifestDto manifest, string table) =>
        Manifest(manifest).ExcludedTables.FirstOrDefault(entry => entry.Name == table)?.Reason;

    /// <summary>Tables the export would silently omit: neither walked nor excluded.</summary>
    public async Task<IReadOnlyList<string>> UnclassifiedTablesAsync(ExportManifestDto manifest, CancellationToken cancellationToken) =>
        (await TablesAsync(cancellationToken)).Except(Walked(manifest)).Except(Excluded(manifest)).ToList();

    public static IReadOnlyList<string> WalkedAndExcluded(ExportManifestDto manifest) =>
        Walked(manifest).Intersect(Excluded(manifest)).ToList();

    /// <summary>Company-owned client data by definition, left out of the client's own export.</summary>
    public async Task<IReadOnlyList<string>> PoliciedButNotWalkedAsync(ExportManifestDto manifest, CancellationToken cancellationToken) =>
        (await PoliciedTablesAsync(cancellationToken)).Except(Walked(manifest)).ToList();

    public async Task<IReadOnlyList<string>> ExclusionsNamingNoTableAsync(ExportManifestDto manifest, CancellationToken cancellationToken) =>
        Excluded(manifest).Except(await TablesAsync(cancellationToken)).ToList();

    /// <summary>
    /// Columns whose name suggests credential material and which an archive would carry: not redacted from their
    /// table, the table not excluded, and not kept on purpose.
    /// </summary>
    public async Task<IReadOnlyList<string>> UnaccountedSuspectColumnsAsync(ExportManifestDto manifest, CancellationToken cancellationToken)
    {
        var excluded = Excluded(manifest).ToHashSet(StringComparer.Ordinal);
        var redacted = Manifest(manifest).Tables
            .SelectMany(table => table.RedactedColumns.Select(column => $"{table.Name}.{column}"))
            .ToHashSet(StringComparer.Ordinal);
        return (await ColumnsAsync(cancellationToken))
            .Where(IsSuspect)
            .Where(column => !excluded.Contains(column[..column.IndexOf('.', StringComparison.Ordinal)]))
            .Where(column => !redacted.Contains(column))
            .Where(column => !KeptOnPurpose.ContainsKey(column))
            .ToList();
    }

    /// <summary>Redactions the manifest names on a column that does not exist — a renamed secret exported in full.</summary>
    public async Task<IReadOnlyList<string>> RedactionsNamingNoColumnAsync(ExportManifestDto manifest, CancellationToken cancellationToken) =>
        Manifest(manifest).Tables
            .SelectMany(table => table.RedactedColumns.Select(column => $"{table.Name}.{column}"))
            .Except(await ColumnsAsync(cancellationToken))
            .ToList();

    /// <summary>A stale exemption: it keeps the list looking complete while matching nothing.</summary>
    public async Task<IReadOnlyList<string>> KeptEntriesNamingNoColumnAsync(CancellationToken cancellationToken) =>
        KeptOnPurpose.Keys.Except(await ColumnsAsync(cancellationToken)).Order(StringComparer.Ordinal).ToList();

    /// <summary>
    /// The tables a <c>WHERE company_id = ?</c> ground truth covers — every table with a <c>company_isolation</c> policy
    /// or a <c>company_id</c> column, less what the manifest excludes and the two walked under their own filters.
    /// </summary>
    public async Task<IReadOnlyList<string>> CompanyScopedTablesAsync(ExportManifestDto manifest, CancellationToken cancellationToken)
    {
        var withCompanyId = await StringsAsync(
            "SELECT DISTINCT table_name::text FROM information_schema.columns WHERE table_schema = 'public' AND column_name = 'company_id'",
            cancellationToken);
        var tables = await TablesAsync(cancellationToken);
        return (await PoliciedTablesAsync(cancellationToken))
            .Union(withCompanyId)
            .Intersect(tables)
            .Except(Excluded(manifest))
            .Except(OwnFilterTables)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// <c>table: archived n, actually m</c> for every company-scoped table whose archived row count differs from a count
    /// taken past every policy — every mismatch, not the first: forty tables at zero is a lost company context, one is a
    /// bug in that table's statement.
    /// </summary>
    public async Task<IReadOnlyList<string>> UnderReadTablesAsync(ExportArchive archive, Guid companyId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(archive);
        var mismatches = new List<string>();
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        foreach (var table in await CompanyScopedTablesAsync(archive.Manifest, cancellationToken))
        {
            await using var count = new NpgsqlCommand(
                $"SELECT count(*) FROM \"{table.Replace("\"", "\"\"", StringComparison.Ordinal)}\" WHERE company_id = @company", connection);
            count.Parameters.AddWithValue("company", companyId);
            var truth = (long)(await count.ExecuteScalarAsync(cancellationToken) ?? 0L);
            var archived = archive.RowsOf(table);
            if (truth != archived)
            {
                mismatches.Add($"{table}: archived {archived}, actually {truth}");
            }
        }

        return mismatches;
    }

    private static bool IsSuspect(string tableDotColumn)
    {
        var column = tableDotColumn[(tableDotColumn.IndexOf('.', StringComparison.Ordinal) + 1)..].ToLowerInvariant();
        return SuspectNameFragments.Any(fragment => column.Contains(fragment, StringComparison.Ordinal));
    }

    private static ExportManifestDto Manifest(ExportManifestDto manifest) =>
        manifest ?? throw new ArgumentNullException(nameof(manifest));

    private async Task<IReadOnlyList<string>> StringsAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenSuperuserAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var values = new List<string>();
        while (await reader.ReadAsync(cancellationToken))
        {
            values.Add(await reader.GetFieldValueAsync<string>(0, cancellationToken));
        }

        return values;
    }
}
