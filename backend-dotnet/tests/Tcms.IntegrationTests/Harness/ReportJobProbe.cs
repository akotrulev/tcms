using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Reads the report job and artifact rows as <c>tcms_owner</c> with the company set (plan 031 Q3), so another company's row
/// is as absent here as it was to the Java tests' app role.
/// </summary>
public sealed class ReportJobProbe(string ownerConnectionString)
{
    public async Task<StoredReportJob> JobAsync(Guid companyId, Guid jobId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            """
            SELECT project_id, definition_id, status, parameters::text, attempts, requested_by, started_at, finished_at,
                   artifact_id, model_artifact_id, error
              FROM report_job WHERE id = @job
            """,
            reader => new StoredReportJob(
                reader.GetGuid(0),
                Value<Guid>(reader, 1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetInt32(4),
                Value<Guid>(reader, 5),
                Value<DateTimeOffset>(reader, 6),
                Value<DateTimeOffset>(reader, 7),
                Value<Guid>(reader, 8),
                Value<Guid>(reader, 9),
                Text(reader, 10)),
            cancellationToken,
            ("job", jobId))).Single();

    public async Task<StoredReportArtifact> ArtifactAsync(Guid companyId, Guid artifactId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            """
            SELECT id, format, storage_key, filter_snapshot::text, data_watermark, generated_by
              FROM report_artifact WHERE id = @artifact
            """,
            reader => new StoredReportArtifact(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                Value<DateTimeOffset>(reader, 4),
                Value<Guid>(reader, 5)),
            cancellationToken,
            ("artifact", artifactId))).Single();

    public Task<long> JobCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM report_job", cancellationToken);

    public Task<long> ArtifactCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        CountAsync(companyId, "SELECT count(*) FROM report_artifact", cancellationToken);

    /// <summary>The artifacts still carrying the saved definition.</summary>
    public Task<long> DefinitionArtifactCountAsync(Guid companyId, Guid definitionId, CancellationToken cancellationToken) =>
        CountAsync(
            companyId,
            "SELECT count(*) FROM report_artifact WHERE definition_id = @definition",
            cancellationToken,
            ("definition", definitionId));

    private static T? Value<T>(NpgsqlDataReader reader, int column)
        where T : struct =>
        reader.IsDBNull(column) ? null : reader.GetFieldValue<T>(column);

    private static string? Text(NpgsqlDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);

    private async Task<long> CountAsync(
        Guid companyId, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters) =>
        (await QueryAsync(companyId, sql, reader => reader.GetInt64(0), cancellationToken, parameters))[0];

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        Guid companyId,
        string sql,
        Func<NpgsqlDataReader, T> read,
        CancellationToken cancellationToken,
        params (string Name, object? Value)[] parameters)
    {
        await using var rows = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await rows.QueryAsync(sql, read, cancellationToken, parameters);
    }
}
