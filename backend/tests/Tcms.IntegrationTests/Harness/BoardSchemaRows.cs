using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One project's board, workflow and issue rows as the superuser, past every policy (plan 030 Q2): what the schema tests write and
/// read, since their subject is what the migrations' own constraints and triggers do.
/// </summary>
public sealed class BoardSchemaRows(SqlSession session, IIdGenerator ids, Guid companyId, Guid projectId, CancellationToken cancellationToken)
{
    public Task<Guid> BoardIdAsync(string name) =>
        session.SingleAsync<Guid>(
            "SELECT id FROM board WHERE project_id = @project AND name = @name",
            cancellationToken,
            ("project", projectId),
            ("name", name));

    public Task<Guid> StatusIdAsync(string name) =>
        session.SingleAsync<Guid>(
            "SELECT id FROM issue_status WHERE project_id = @project AND name = @name",
            cancellationToken,
            ("project", projectId),
            ("name", name));

    public Task<Guid> FirstClaimedStatusAsync(Guid boardId) =>
        session.SingleAsync<Guid>(
            """
            SELECT s.status_id FROM board_column_status s
              JOIN board_column c ON c.id = s.column_id
             WHERE s.board_id = @board
             ORDER BY c."position"
             LIMIT 1
            """,
            cancellationToken,
            ("board", boardId));

    public async Task<Guid> ColumnAsync(Guid boardId, string name, int position, Guid defaultStatusId)
    {
        var id = ids.NewId();
        await session.ExecuteAsync(
            """
            INSERT INTO board_column (id, company_id, board_id, name, "position", wip_limit, default_status_id)
            VALUES (@id, @company, @board, @name, @position, NULL, @status)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("board", boardId),
            ("name", name),
            ("position", position),
            ("status", defaultStatusId));
        return id;
    }

    public Task ClaimAsync(Guid boardId, Guid columnId, Guid statusId) =>
        session.ExecuteAsync(
            "INSERT INTO board_column_status (company_id, board_id, column_id, status_id) VALUES (@company, @board, @column, @status)",
            cancellationToken,
            ("company", companyId),
            ("board", boardId),
            ("column", columnId),
            ("status", statusId));

    /// <summary>Folds the statuses onto one column, taking each from the column that held it: a status is claimed once per board.</summary>
    public async Task MoveClaimsAsync(Guid boardId, Guid columnId, params Guid[] statusIds)
    {
        ArgumentNullException.ThrowIfNull(statusIds);
        foreach (var statusId in statusIds)
        {
            await session.ExecuteAsync(
                "DELETE FROM board_column_status WHERE board_id = @board AND status_id = @status",
                cancellationToken,
                ("board", boardId),
                ("status", statusId));
            await ClaimAsync(boardId, columnId, statusId);
        }
    }

    /// <summary>
    /// An issue written straight into the table. A null <paramref name="rank"/> leaves the column out of the insert, which is the only
    /// way to reach the trigger.
    /// </summary>
    public async Task<Guid> IssueAsync(long keySeq, decimal? rank)
    {
        var id = ids.NewId();
        var parameters = new List<(string Name, object Value)>
        {
            ("id", id),
            ("company", companyId),
            ("project", projectId),
            ("seq", keySeq),
            ("key", $"BS-{keySeq}"),
            ("title", $"rank fixture {keySeq}"),
        };
        var (column, value) = rank is null ? (string.Empty, string.Empty) : (", rank", ", @rank");
        if (rank is { } given)
        {
            parameters.Add(("rank", given));
        }

        await session.ExecuteAsync(
            $"""
            INSERT INTO issue (id, company_id, project_id, key_seq, issue_key, type_id, status_id, title{column})
            VALUES (@id, @company, @project, @seq, @key,
                    (SELECT id FROM issue_type WHERE project_id = @project AND name = 'Task'),
                    (SELECT id FROM issue_status WHERE project_id = @project AND name = 'New'),
                    @title{value})
            """,
            cancellationToken,
            [.. parameters]);
        return id;
    }

    public Task<decimal> RankOfAsync(Guid issueId) =>
        session.SingleAsync<decimal>("SELECT rank FROM issue WHERE id = @id", cancellationToken, ("id", issueId));

    /// <summary>Drops one status the way the workflow service does: its transitions first, which would otherwise refuse the delete.</summary>
    public async Task RetireStatusAsync(string name)
    {
        var statusId = await StatusIdAsync(name);
        await session.ExecuteAsync(
            "DELETE FROM issue_transition WHERE from_status_id = @status OR to_status_id = @status",
            cancellationToken,
            ("status", statusId));
        var deleted = await session.SingleAsync<Guid>(
            "DELETE FROM issue_status WHERE id = @status RETURNING id", cancellationToken, ("status", statusId));
        Assert.That(deleted, Is.EqualTo(statusId), $"the fixture must retire {name}");
    }

    /// <summary>Rows the project holds in <paramref name="table"/>, which is one of the seed function's.</summary>
    public Task<long> RowsOfProjectAsync(string table) =>
        session.SingleAsync<long>($"SELECT count(*) FROM {table} WHERE project_id = @project", cancellationToken, ("project", projectId));

    public Task<long> ColumnCountAsync(Guid boardId) =>
        session.SingleAsync<long>("SELECT count(*) FROM board_column WHERE board_id = @board", cancellationToken, ("board", boardId));

    public Task<long> ClaimCountAsync(Guid boardId) =>
        session.SingleAsync<long>("SELECT count(*) FROM board_column_status WHERE board_id = @board", cancellationToken, ("board", boardId));

    public Task<long> ClaimCountAsync(Guid boardId, Guid statusId) =>
        session.SingleAsync<long>(
            "SELECT count(*) FROM board_column_status WHERE board_id = @board AND status_id = @status",
            cancellationToken,
            ("board", boardId),
            ("status", statusId));

    public Task<long> ColumnsDefaultingToAsync(Guid boardId, Guid statusId) =>
        session.SingleAsync<long>(
            "SELECT count(*) FROM board_column WHERE board_id = @board AND default_status_id = @status",
            cancellationToken,
            ("board", boardId),
            ("status", statusId));

    public Task<long> ColumnExistsAsync(Guid columnId) =>
        session.SingleAsync<long>("SELECT count(*) FROM board_column WHERE id = @column", cancellationToken, ("column", columnId));

    public Task<Guid> DefaultStatusOfAsync(Guid columnId) =>
        session.SingleAsync<Guid>("SELECT default_status_id FROM board_column WHERE id = @column", cancellationToken, ("column", columnId));

    /// <summary>The project's statuses that no column of any of its boards claims.</summary>
    public Task<long> UnclaimedStatusCountAsync() =>
        session.SingleAsync<long>(
            """
            SELECT count(*) FROM issue_status s
             WHERE s.project_id = @project
               AND NOT EXISTS (SELECT 1 FROM board_column_status c
                                 JOIN board b ON b.id = c.board_id
                                WHERE b.project_id = @project AND c.status_id = s.id)
            """,
            cancellationToken,
            ("project", projectId));
}
