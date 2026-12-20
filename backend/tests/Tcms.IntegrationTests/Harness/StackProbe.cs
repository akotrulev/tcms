namespace Tcms.IntegrationTests.Harness;

/// <summary>One stack of a project and how many <c>OPEN</c> releases it holds (plan 036 Q1).</summary>
public sealed record StackOpenCount(string Name, bool Archived, long OpenReleases);

/// <summary>An issue's stack, release and in-the-release instant as stored, and whether it is deleted.</summary>
public sealed record IssuePlacement(Guid? StackId, Guid? ReleaseId, DateTimeOffset? IncludedAt, DateTimeOffset? DeletedAt);

/// <summary>What <c>issue_fact</c> holds of an issue's placement, as the projection wrote it.</summary>
public sealed record FactPlacement(Guid? StackId, Guid? ReleaseId, DateTimeOffset? AssignedAt, DateTimeOffset? IncludedAt);

/// <summary>
/// Stack, release and placement rows as <c>tcms_owner</c> with the company set (plan 036 Q1): what an operation left that no
/// endpoint serves, and the count of open releases per stack the whole feature rests on.
/// </summary>
public sealed class StackProbe(string ownerConnectionString)
{
    /// <summary>Every stack of the project, archived ones included, with its count of <c>OPEN</c> releases, by name.</summary>
    public Task<IReadOnlyList<StackOpenCount>> OpenReleaseCountsAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT s.name, s.archived_at IS NOT NULL, count(r.id) FILTER (WHERE r.status = 'OPEN')
              FROM stack s LEFT JOIN release r ON r.stack_id = s.id
             WHERE s.project_id = @project
             GROUP BY s.id, s.name, s.archived_at
             ORDER BY s.name
            """,
            reader => new StackOpenCount(reader.GetString(0), reader.GetBoolean(1), reader.GetInt64(2)),
            cancellationToken,
            ("project", projectId));

    /// <summary>Every release of the project as <c>Stack Version STATUS</c>, with <c> closed</c> appended when it has a <c>closed_at</c>, by stack then version.</summary>
    public Task<IReadOnlyList<string>> ReleaseLinesAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT s.name || ' ' || r.version || ' ' || r.status || CASE WHEN r.closed_at IS NULL THEN '' ELSE ' closed' END
              FROM release r JOIN stack s ON s.id = r.stack_id
             WHERE r.project_id = @project
             ORDER BY s.name, r.sort_key
            """,
            reader => reader.GetString(0),
            cancellationToken,
            ("project", projectId));

    public Task<long> StackCountAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId, "SELECT count(*) FROM stack WHERE project_id = @project", reader => reader.GetInt64(0), cancellationToken, ("project", projectId));

    public Task<long> ReleaseCountAsync(Guid companyId, Guid stackId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId, "SELECT count(*) FROM release WHERE stack_id = @stack", reader => reader.GetInt64(0), cancellationToken, ("stack", stackId));

    public Task<long> ReleaseCountOfProjectAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId, "SELECT count(*) FROM release WHERE project_id = @project", reader => reader.GetInt64(0), cancellationToken, ("project", projectId));

    /// <summary>The id of the project's stack called <paramref name="name"/>.</summary>
    public Task<Guid> StackIdAsync(Guid companyId, Guid projectId, string name, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT id FROM stack WHERE project_id = @project AND name = @name",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("project", projectId),
            ("name", name));

    /// <summary>The id of the one <c>OPEN</c> release of <paramref name="stackId"/>.</summary>
    public Task<Guid> OpenReleaseIdAsync(Guid companyId, Guid stackId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT id FROM release WHERE stack_id = @stack AND status = 'OPEN'",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("stack", stackId));

    /// <summary>The id of the project's release of <paramref name="version"/>, whichever stack holds it; null when no release has it.</summary>
    public async Task<Guid?> ReleaseIdAsync(Guid companyId, Guid projectId, string version, CancellationToken cancellationToken)
    {
        var rows = await QueryAsync(
            companyId,
            "SELECT id FROM release WHERE project_id = @project AND version = @version",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("project", projectId),
            ("version", version));
        return rows.Count == 1 ? rows[0] : null;
    }

    public Task<string> StackNameOfAsync(Guid companyId, Guid stackId, CancellationToken cancellationToken) =>
        SingleAsync(companyId, "SELECT name FROM stack WHERE id = @stack", reader => reader.GetString(0), cancellationToken, ("stack", stackId));

    public Task<IReadOnlyList<string>> StackNamesByPositionAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT name FROM stack WHERE project_id = @project AND archived_at IS NULL ORDER BY \"position\", name",
            reader => reader.GetString(0),
            cancellationToken,
            ("project", projectId));

    public async Task<IssuePlacement> PlacementAsync(Guid companyId, string issueKey, CancellationToken cancellationToken) =>
        await SingleAsync(
            companyId,
            "SELECT stack_id, release_id, release_included_at, deleted_at FROM issue WHERE issue_key = @key",
            reader => new IssuePlacement(
                reader.IsDBNull(0) ? null : reader.GetGuid(0),
                reader.IsDBNull(1) ? null : reader.GetGuid(1),
                reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                reader.IsDBNull(3) ? null : reader.GetFieldValue<DateTimeOffset>(3)),
            cancellationToken,
            ("key", issueKey));

    public async Task<FactPlacement> FactPlacementAsync(Guid companyId, string issueKey, CancellationToken cancellationToken) =>
        await SingleAsync(
            companyId,
            "SELECT stack_id, release_id, release_assigned_at, release_included_at FROM issue_fact WHERE issue_key = @key",
            reader => new FactPlacement(
                reader.IsDBNull(0) ? null : reader.GetGuid(0),
                reader.IsDBNull(1) ? null : reader.GetGuid(1),
                reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                reader.IsDBNull(3) ? null : reader.GetFieldValue<DateTimeOffset>(3)),
            cancellationToken,
            ("key", issueKey));

    public Task<Guid?> RepositoryStackAsync(Guid companyId, Guid repositoryId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT stack_id FROM project_repository WHERE id = @repository",
            reader => reader.IsDBNull(0) ? (Guid?)null : reader.GetGuid(0),
            cancellationToken,
            ("repository", repositoryId));

    /// <summary>The audit events of the company that name <paramref name="targetId"/> among their targets.</summary>
    public Task<long> AuditEventsAboutAsync(Guid companyId, Guid targetId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT count(*) FROM audit_event WHERE @target = ANY(target_ids)",
            reader => reader.GetInt64(0),
            cancellationToken,
            ("target", targetId));

    /// <summary>Outbox rows of the company whose event type reads as <c>StackChanged</c> in any spelling.</summary>
    public Task<long> StackChangedEventsAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT count(*) FROM outbox WHERE replace(replace(lower(event_type), '_', ''), '.', '') LIKE '%stackchanged%'",
            reader => reader.GetInt64(0),
            cancellationToken);

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        Guid companyId, string sql, Func<Npgsql.NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(sql, read, cancellationToken, parameters);
    }

    private async Task<T> SingleAsync<T>(
        Guid companyId, string sql, Func<Npgsql.NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        var rows = await QueryAsync(companyId, sql, read, cancellationToken, parameters);
        return rows.Count == 1 ? rows[0] : throw new InvalidOperationException($"{rows.Count} rows, not one, from: {sql}");
    }
}
