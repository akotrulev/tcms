using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tracker.Releases;

/// <summary>A test case, as much of one as a card roll-up, a story panel or a blocker row renders.</summary>
internal sealed record CaseRef(Guid Id, string Key, string Title);

/// <summary>What a case last did, anywhere. A case that never ran has no row, or a row of nulls.</summary>
internal sealed record LastResult(Guid CaseId, string? StatusKind, DateTime? ExecutedAt, string? ReleaseVersion);

/// <summary>What a case last did against one release version.</summary>
internal sealed record VersionResult(
    Guid CaseId, string StatusKind, bool CountsAsPass, DateTime ExecutedAt, Guid RunId, Guid? ExecutedBy);

/// <summary>The run a readiness answer came from.</summary>
internal sealed record RunRef(Guid RunId, string Name, DateTime ExecutedAt, Guid? ExecutedBy);

/// <summary>
/// The Java <c>ReleaseFacts</c>: the one place this module names a table it does not own (plan 030 D8). The SQL is the Java's,
/// each with its <c>file:line</c>; the only changes are the column aliases EF maps by and <c>IN (:ids)</c> written
/// <c>= ANY(...)</c>. No company predicate, as in the Java: row-level security is the company.
/// </summary>
internal sealed class ReleaseFacts(TcmsDbContext db)
{
    /// <summary>The live cases of <paramref name="projectId"/> among <paramref name="caseIds"/>, by id.</summary>
    public async Task<IReadOnlyDictionary<Guid, CaseRef>> CasesOfAsync(
        Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        if (caseIds.Count == 0)
        {
            return new Dictionary<Guid, CaseRef>();
        }

        var wanted = caseIds.ToArray();

        // backend/src/main/java/com/tcms/tracker/release/ReleaseFacts.java:170
        var rows = await db.Database.SqlQuery<CaseRef>(
            $"""
            SELECT c.id AS "Id", c.key AS "Key", c.title AS "Title"
              FROM test_case c
             WHERE c.project_id = {projectId}
               AND c.id = ANY({wanted})
               AND c.deleted_at IS NULL
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id);
    }

    /// <summary>Which of <paramref name="keys"/> are keys of live cases of <paramref name="projectId"/>.</summary>
    public async Task<IReadOnlyList<string>> LiveCaseKeysAsync(
        Guid projectId, IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        if (keys.Count == 0)
        {
            return [];
        }

        var wanted = keys.ToArray();
        return await db.Database.SqlQuery<string>(
            $"""
            SELECT c.key AS "Value"
              FROM test_case c
             WHERE c.project_id = {projectId}
               AND c.key = ANY({wanted})
               AND c.deleted_at IS NULL
            """).ToListAsync(cancellationToken);
    }

    /// <summary><c>case_health</c>'s latest result of each case that has a row, by case id.</summary>
    public async Task<IReadOnlyDictionary<Guid, LastResult>> LastResultsOfAsync(
        IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        if (caseIds.Count == 0)
        {
            return new Dictionary<Guid, LastResult>();
        }

        var wanted = caseIds.ToArray();

        // backend/src/main/java/com/tcms/tracker/release/ReleaseFacts.java:187
        var rows = await db.Database.SqlQuery<LastResult>(
            $"""
            SELECT h.case_id AS "CaseId", h.last_status_kind AS "StatusKind", h.last_executed_at AS "ExecutedAt",
                   h.last_release_version AS "ReleaseVersion"
              FROM case_health h
             WHERE h.case_id = ANY({wanted})
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.CaseId);
    }

    /// <summary>
    /// The latest result of each case <em>against this release</em>, by case id: readiness is this statement. The latest rather
    /// than the best, so a failure nobody re-ran is a failure.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, VersionResult>> LatestPerCaseForReleaseAsync(
        ResultScope release, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        if (caseIds.Count == 0 || string.IsNullOrWhiteSpace(release.Version))
        {
            return new Dictionary<Guid, VersionResult>();
        }

        // backend/src/main/java/com/tcms/tracker/release/ReleaseFacts.java:205, matched on the stack as well (plan 036)
        var rows = await db.Database.SqlQueryRaw<VersionResult>(
            LatestPerCaseSql,
            [.. release.Parameters(), new NpgsqlParameter<Guid[]>("caseIds", [.. caseIds])]).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.CaseId);
    }

    /// <summary>The newest execution of these cases against this release and its run, or null when none has run.</summary>
    public async Task<RunRef?> LatestRunForReleaseAsync(
        ResultScope release, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        if (caseIds.Count == 0 || string.IsNullOrWhiteSpace(release.Version))
        {
            return null;
        }

        // backend/src/main/java/com/tcms/tracker/release/ReleaseFacts.java:222, matched on the stack as well (plan 036)
        var rows = await db.Database.SqlQueryRaw<RunRef>(
            LatestRunSql,
            [.. release.Parameters(), new NpgsqlParameter<Guid[]>("caseIds", [.. caseIds])]).ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }

    /// <summary>
    /// How many results CI posted for this release's version with no stack while another stack holds that version too: they
    /// count for neither release, and the team's fix is to name the stack. Zero when only this release holds the version.
    /// </summary>
    public async Task<int> ResultsWithoutStackAsync(ResultScope release, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(release.Version))
        {
            return 0;
        }

        var rows = await db.Database.SqlQueryRaw<long>(WithoutStackSql, release.Parameters()).ToListAsync(cancellationToken);
        return checked((int)rows[0]);
    }

    /// <summary>
    /// The results of one release: the version's text, and the stack's name compared in any case. A result naming no stack belongs
    /// to the release only when no other release of the project has that version. A result whose run is gone names no stack.
    /// </summary>
    private const string ResultsOfRelease = """
          FROM execution_fact f
          LEFT JOIN test_run r ON r.id = f.run_id
         WHERE f.project_id = @project
           AND f.release_version = @version
           AND f.executed_at IS NOT NULL
           AND (lower(r.release_stack) = (SELECT lower(s.name) FROM stack s WHERE s.id = @stack)
                OR (r.release_stack IS NULL
                    AND (SELECT count(*) FROM release x WHERE x.project_id = @project AND x.version = @version) = 1))
        """;

    private const string LatestPerCaseSql = """
        SELECT DISTINCT ON (f.case_id)
               f.case_id AS "CaseId", f.status_kind AS "StatusKind", f.counts_as_pass AS "CountsAsPass",
               f.executed_at AS "ExecutedAt", f.run_id AS "RunId", f.executed_by AS "ExecutedBy"
        """ + "\n" + ResultsOfRelease + """

           AND f.case_id = ANY(@caseIds)
         ORDER BY f.case_id, f.executed_at DESC
        """;

    private const string LatestRunSql = """
        SELECT f.run_id AS "RunId", r.name AS "Name", f.executed_at AS "ExecutedAt", f.executed_by AS "ExecutedBy"
        """ + "\n" + ResultsOfRelease + """

           AND r.id IS NOT NULL
           AND f.case_id = ANY(@caseIds)
         ORDER BY f.executed_at DESC
         LIMIT 1
        """;

    private const string WithoutStackSql = """
        SELECT count(*) AS "Value"
          FROM execution_fact f
          LEFT JOIN test_run r ON r.id = f.run_id
         WHERE f.project_id = @project
           AND f.release_version = @version
           AND f.executed_at IS NOT NULL
           AND r.release_stack IS NULL
           AND (SELECT count(*) FROM release x WHERE x.project_id = @project AND x.version = @version) > 1
        """;
}

/// <summary>The release whose results are wanted: the project, the stack by id (its name is what a result names) and the version.</summary>
internal sealed record ResultScope(Guid ProjectId, Guid StackId, string Version)
{
    public object[] Parameters() =>
    [
        new NpgsqlParameter<Guid>("project", ProjectId),
        new NpgsqlParameter<Guid>("stack", StackId),
        new NpgsqlParameter<string>("version", Version),
    ];
}
