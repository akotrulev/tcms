using Npgsql;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// An issue as the database holds it for plan 037: its status and the role that status holds, its stack, release and the instant it entered
/// the release, its Blocked mark, and when it entered its status and was done.
/// </summary>
public sealed record IssueMarks(
    Guid StatusId,
    string StatusName,
    IssueStatusRole? StatusRole,
    Guid? StackId,
    Guid? ReleaseId,
    DateTimeOffset? IncludedAt,
    DateTimeOffset? BlockedAt,
    string? BlockedReason,
    Guid? BlockedBy,
    DateTimeOffset StatusEnteredAt,
    DateTimeOffset? DoneAt);

/// <summary>
/// Rows plan 037 adds, as <c>tcms_owner</c> with the company set (Q1): the marks of an issue, the status that holds a role, the types
/// flagged for refinement, the issues a release holds, the audit entries about an issue and the outbox rows still pending.
/// </summary>
public sealed class BoardProbe(string ownerConnectionString)
{
    public async Task<IssueMarks> MarksAsync(Guid companyId, string key, CancellationToken cancellationToken) =>
        await SingleAsync(
            companyId,
            """
            SELECT s.id, s.name, s.role, i.stack_id, i.release_id, i.release_included_at, i.blocked_at, i.blocked_reason,
                   i.blocked_by, i.status_entered_at, i.done_at
              FROM issue i JOIN issue_status s ON s.id = i.status_id WHERE i.issue_key = @key
            """,
            reader => new IssueMarks(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : Enum.Parse<IssueStatusRole>(reader.GetString(2)),
                reader.IsDBNull(3) ? null : reader.GetGuid(3),
                reader.IsDBNull(4) ? null : reader.GetGuid(4),
                reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5),
                reader.IsDBNull(6) ? null : reader.GetFieldValue<DateTimeOffset>(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetGuid(8),
                reader.GetFieldValue<DateTimeOffset>(9),
                reader.IsDBNull(10) ? null : reader.GetFieldValue<DateTimeOffset>(10)),
            cancellationToken,
            ("key", key));

    /// <summary>The id of the project's status that holds <paramref name="role"/>; null when none does, as on the old seed.</summary>
    public async Task<Guid?> StatusIdOfRoleAsync(Guid companyId, Guid projectId, IssueStatusRole role, CancellationToken cancellationToken)
    {
        var rows = await QueryAsync(
            companyId,
            "SELECT id FROM issue_status WHERE project_id = @project AND role = @role",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("project", projectId),
            ("role", role.ToString()));
        return rows.Count == 1 ? rows[0] : null;
    }

    /// <summary>The id of the project's first status by position.</summary>
    public Task<Guid> FirstStatusIdAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT id FROM issue_status WHERE project_id = @project ORDER BY \"position\" LIMIT 1",
            reader => reader.GetGuid(0),
            cancellationToken,
            ("project", projectId));

    /// <summary>The names of the project's issue types flagged <c>needs_refinement</c>, sorted.</summary>
    public Task<IReadOnlyList<string>> NeedsRefinementTypesAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT name FROM issue_type WHERE project_id = @project AND needs_refinement ORDER BY name",
            reader => reader.GetString(0),
            cancellationToken,
            ("project", projectId));

    /// <summary>How many issues <paramref name="releaseId"/> holds as included (a <c>release_included_at</c> set).</summary>
    public Task<long> IncludedInAsync(Guid companyId, Guid releaseId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT count(*) FROM issue WHERE release_id = @release AND release_included_at IS NOT NULL AND deleted_at IS NULL",
            reader => reader.GetInt64(0),
            cancellationToken,
            ("release", releaseId));

    /// <summary>The next unreserved issue number of the project.</summary>
    public Task<long> NextIssueNumberAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT next_value FROM project_key_sequence WHERE project_id = @project",
            reader => reader.GetInt64(0),
            cancellationToken,
            ("project", projectId));

    /// <summary>The audit actions that name <paramref name="targetId"/>, oldest first.</summary>
    public Task<IReadOnlyList<string>> ActionsAboutAsync(Guid companyId, Guid targetId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            "SELECT action FROM audit_event WHERE @target = ANY(target_ids) ORDER BY occurred_at, xmin::text::bigint",
            reader => reader.GetString(0),
            cancellationToken,
            ("target", targetId));

    /// <summary>The <c>changes</c> of the audit rows of <paramref name="action"/> that name <paramref name="targetId"/>, as text, newest first.</summary>
    public Task<IReadOnlyList<string>> ChangesOfAsync(Guid companyId, string action, Guid targetId, CancellationToken cancellationToken) =>
        QueryAsync(
            companyId,
            """
            SELECT changes::text FROM audit_event WHERE action = @action AND @target = ANY(target_ids)
             ORDER BY occurred_at DESC, xmin::text::bigint DESC
            """,
            reader => reader.GetString(0),
            cancellationToken,
            ("action", action),
            ("target", targetId));

    /// <summary>The <c>tracker.issues_changed</c> rows of the company not yet sent.</summary>
    public Task<long> PendingIssuesChangedAsync(Guid companyId, CancellationToken cancellationToken) =>
        SingleAsync(
            companyId,
            "SELECT count(*) FROM outbox WHERE event_type = 'tracker.issues_changed' AND status = 'PENDING'",
            reader => reader.GetInt64(0),
            cancellationToken);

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
