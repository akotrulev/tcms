using Npgsql;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Tracker rows as <c>tcms_owner</c> with the company set, on the run's database (plan 030 Q1): what the tracker writes that no
/// endpoint serves, and the outbox rows it records.
/// </summary>
public sealed class TrackerProbe(string ownerConnectionString)
{
    /// <summary>The <c>issue_fact</c> row of <paramref name="issueKey"/>; none is the finding, named.</summary>
    public async Task<IssueFactRow> FactAsync(Guid companyId, string issueKey, CancellationToken cancellationToken)
    {
        var rows = await QueryAsync(
            companyId,
            """
            SELECT issue_id, issue_key, title, type_name, type_level, counts_toward_completion, status_name, status_kind,
                   epic_id, parent_id, created_at, status_entered_at, done_at, release_assigned_at, deleted_at, stack_id,
                   release_included_at
              FROM issue_fact WHERE issue_key = @key
            """,
            reader => new IssueFactRow(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetBoolean(5),
                reader.GetString(6),
                reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetGuid(8),
                reader.IsDBNull(9) ? null : reader.GetGuid(9),
                reader.GetFieldValue<DateTimeOffset>(10),
                reader.GetFieldValue<DateTimeOffset>(11),
                reader.IsDBNull(12) ? null : reader.GetFieldValue<DateTimeOffset>(12),
                reader.IsDBNull(13) ? null : reader.GetFieldValue<DateTimeOffset>(13),
                reader.IsDBNull(14) ? null : reader.GetFieldValue<DateTimeOffset>(14),
                reader.IsDBNull(15) ? null : reader.GetGuid(15),
                reader.IsDBNull(16) ? null : reader.GetFieldValue<DateTimeOffset>(16)),
            cancellationToken,
            ("key", issueKey));
        return rows.Count == 1
            ? rows[0]
            : throw new InvalidOperationException($"Expected one issue_fact row for {issueKey}, found {rows.Count}.");
    }

    public Task<long> FactCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(companyId, "SELECT count(*) FROM issue_fact", reader => reader.GetInt64(0), cancellationToken);

    public Task<long> MirroredDocLinkCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(companyId, "SELECT count(*) FROM issue_doc_link", reader => reader.GetInt64(0), cancellationToken);

    public Task<Guid> IssueIdAsync(Guid companyId, string issueKey, CancellationToken cancellationToken) =>
        SingleAsync(companyId, "SELECT id FROM issue WHERE issue_key = @key", reader => reader.GetGuid(0), cancellationToken, ("key", issueKey));

    public Task<IReadOnlyList<string>> DocLinkSourceTypesAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(companyId, "SELECT source_type FROM doc_link", reader => reader.GetString(0), cancellationToken);

    public Task<Guid> TypeIdAsync(Guid companyId, Guid projectId, string name, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT id FROM issue_type WHERE project_id = @project AND name = @name",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("project", projectId),
            ("name", name));

    public Task<Guid> StatusIdAsync(Guid companyId, Guid projectId, string name, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT id FROM issue_status WHERE project_id = @project AND name = @name",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("project", projectId),
            ("name", name));

    /// <summary>The company's recorded <c>work.item_assigned</c> rows, oldest first.</summary>
    public Task<IReadOnlyList<RecordedAssignment>> AssignmentsAsync(Guid companyId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT aggregate_type, aggregate_id, (payload->>'itemId')::uuid, payload->>'title',
                   (payload->>'projectId')::uuid, (payload->>'assigneeId')::uuid
              FROM outbox WHERE event_type = 'work.item_assigned' ORDER BY created_at, id
            """,
            reader => new RecordedAssignment(
                reader.GetString(0), reader.GetGuid(1), reader.GetGuid(2), reader.GetString(3), reader.GetGuid(4), reader.GetGuid(5)),
            cancellationToken);

    /// <summary>How many <c>tracker.issues_changed</c> rows the company holds; the event is coalesced, so this is not a write count.</summary>
    public Task<long> IssuesChangedCountAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT count(*) FROM outbox WHERE event_type = 'tracker.issues_changed'",
            reader => reader.GetInt64(0),
            cancellationToken);

    /// <summary>The project's statuses in workflow order, as the workflow read would serve them, without asking for it.</summary>
    public Task<IReadOnlyList<IssueStatusRef>> StatusesAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT id, name, kind, \"position\", role FROM issue_status WHERE project_id = @project ORDER BY \"position\"",
            reader => new IssueStatusRef(
                reader.GetGuid(0),
                Enum.Parse<IssueStatusKind>(reader.GetString(2)),
                reader.GetString(1),
                reader.GetInt32(3),
                reader.IsDBNull(4) ? null : Enum.Parse<IssueStatusRole>(reader.GetString(4))),
            cancellationToken,
            ("project", projectId));

    public Task<Guid> BoardIdAsync(Guid companyId, Guid projectId, string name, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT id FROM board WHERE project_id = @project AND name = @name",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("project", projectId),
            ("name", name));

    public Task<long> IssueCountAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT count(*) FROM issue WHERE project_id = @project",
            reader => reader.GetInt64(0),
            cancellationToken,
            ("project", projectId));

    public Task<string> StatusNameOfAsync(Guid companyId, string issueKey, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT s.name FROM issue i JOIN issue_status s ON s.id = i.status_id WHERE i.issue_key = @key",
            reader => reader.GetString(0),
            cancellationToken,
            ("key", issueKey));

    /// <summary>The keys of the project's live issues in backlog order, ties broken as the backlog breaks them.</summary>
    public Task<IReadOnlyList<string>> RankedKeysAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT issue_key FROM issue WHERE project_id = @project AND deleted_at IS NULL ORDER BY rank, created_at, id",
            reader => reader.GetString(0),
            cancellationToken,
            ("project", projectId));

    /// <summary>The ranks of the project's live issues in backlog order, as text: <c>numeric</c> has more digits than a decimal holds.</summary>
    public Task<IReadOnlyList<string>> RanksAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT trim_scale(rank)::text FROM issue WHERE project_id = @project AND deleted_at IS NULL ORDER BY rank, created_at, id",
            reader => reader.GetString(0),
            cancellationToken,
            ("project", projectId));

    public Task<decimal> RankOfAsync(Guid companyId, string issueKey, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT rank FROM issue WHERE issue_key = @key",
            reader => reader.GetDecimal(0),
            cancellationToken,
            ("key", issueKey));

    private async Task<IReadOnlyList<T>> QueryAsync<T>(
        Guid companyId, string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(ownerConnectionString, companyId, cancellationToken);
        return await transaction.QueryAsync(sql, read, cancellationToken, parameters);
    }

    private async Task<T> SingleAsync<T>(
        Guid companyId, string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
    {
        var rows = await QueryAsync(companyId, sql, read, cancellationToken, parameters);
        return rows.Count == 1 ? rows[0] : throw new InvalidOperationException($"{rows.Count} rows, not one, from: {sql}");
    }
}

/// <summary>One <c>issue_fact</c> row, the columns the projection tests read.</summary>
public sealed record IssueFactRow(
    Guid IssueId,
    string IssueKey,
    string Title,
    string TypeName,
    string TypeLevel,
    bool CountsTowardCompletion,
    string StatusName,
    string StatusKind,
    Guid? EpicId,
    Guid? ParentId,
    DateTimeOffset CreatedAt,
    DateTimeOffset StatusEnteredAt,
    DateTimeOffset? DoneAt,
    DateTimeOffset? ReleaseAssignedAt,
    DateTimeOffset? DeletedAt,
    Guid? StackId,
    DateTimeOffset? ReleaseIncludedAt);

/// <summary>A recorded <c>work.item_assigned</c> row: what it is about and its payload's members.</summary>
public sealed record RecordedAssignment(
    string AggregateType, Guid AggregateId, Guid ItemId, string Title, Guid ProjectId, Guid AssigneeId);
