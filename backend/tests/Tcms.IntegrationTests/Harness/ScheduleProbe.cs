using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The columns of a schedule a fire moves, and the document it asks with.</summary>
public sealed record StoredSchedule(
    DateTimeOffset? NextFireAt, DateTimeOffset? LastFiredAt, Guid? LastRunId, string? LastFireError, string ScopeRequest);

/// <summary>A live run as stored, with what says who or what made it.</summary>
public sealed record FiredRun(Guid Id, string Name, string Source, Guid? CreatedBy, string? ScopeRequest);

/// <summary>Reads schedules and the runs they made as <c>tcms_owner</c>, in a transaction set to the company (plan 028 Q5).</summary>
public sealed class ScheduleProbe(string ownerConnectionString)
{
    public async Task<long> ScheduleCountAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        (await QueryAsync(
            companyId,
            "SELECT count(*) FROM run_schedule WHERE project_id = @project",
            reader => reader.GetInt64(0),
            cancellationToken,
            ("project", projectId)))[0];

    public async Task<StoredSchedule> ScheduleAsync(Guid companyId, Guid scheduleId, CancellationToken cancellationToken)
    {
        var rows = await QueryAsync(
            companyId,
            "SELECT next_fire_at, last_fired_at, last_run_id, last_fire_error, scope_request::text FROM run_schedule WHERE id = @schedule",
            reader => new StoredSchedule(
                reader.IsDBNull(0) ? null : reader.GetFieldValue<DateTimeOffset>(0),
                reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1),
                reader.IsDBNull(2) ? null : reader.GetGuid(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetString(4)),
            cancellationToken,
            ("schedule", scheduleId));
        return rows.Count == 1 ? rows[0] : throw new InvalidOperationException($"No schedule {scheduleId} in company {companyId}.");
    }

    /// <summary>The company's live runs, oldest first.</summary>
    public Task<IReadOnlyList<FiredRun>> LiveRunsAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT id, name, source, created_by, scope_request::text FROM test_run WHERE deleted_at IS NULL ORDER BY created_at, id",
            reader => new FiredRun(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetGuid(3),
                reader.IsDBNull(4) ? null : reader.GetString(4)),
            cancellationToken);

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        Guid companyId, string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(sql, read, cancellationToken, parameters);
    }
}
