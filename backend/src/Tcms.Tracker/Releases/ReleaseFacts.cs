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
/// each with its <c>file:line</c>; the changes are the column aliases EF maps by, <c>IN (:ids)</c> written <c>= ANY(...)</c>,
/// and the results of releases asked for all at once. No company predicate, as in the Java: row-level security is the company.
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
    /// The latest result of each case <em>against each release</em>, by release id: readiness is this statement. The latest
    /// rather than the best, so a failure nobody re-ran is a failure.
    /// </summary>
    /// <param name="cases">The cases wanted of each release, by release id.</param>
    public async Task<ILookup<Guid, VersionResult>> LatestPerCaseForReleasesAsync(
        Guid projectId,
        IReadOnlyCollection<ResultScope> releases,
        ILookup<Guid, Guid> cases,
        CancellationToken cancellationToken)
    {
        // backend/src/main/java/com/tcms/tracker/release/ReleaseFacts.java:205, matched on the stack as well (plan 036)
        var rows = await OfCasesAsync<ResultRow>(LatestPerCaseSql, projectId, releases, cases, cancellationToken);
        return rows.ToLookup(
            row => row.ReleaseId,
            row => new VersionResult(row.CaseId, row.StatusKind, row.CountsAsPass, row.ExecutedAt, row.RunId, row.ExecutedBy));
    }

    /// <summary>
    /// The newest execution of each release's cases against it and its run, by release id; no entry where none has run.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, RunRef>> LatestRunForReleasesAsync(
        Guid projectId,
        IReadOnlyCollection<ResultScope> releases,
        ILookup<Guid, Guid> cases,
        CancellationToken cancellationToken)
    {
        // backend/src/main/java/com/tcms/tracker/release/ReleaseFacts.java:222, matched on the stack as well (plan 036)
        var rows = await OfCasesAsync<RunRow>(LatestRunSql, projectId, releases, cases, cancellationToken);
        return rows.ToDictionary(
            row => row.ReleaseId, row => new RunRef(row.RunId, row.Name, row.ExecutedAt, row.ExecutedBy));
    }

    /// <summary>
    /// How many results CI posted for each release's version with no stack while another stack holds that version too, by
    /// release id: they count for neither release, and the team's fix is to name the stack. No entry where the count is zero.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, int>> ResultsWithoutStackAsync(
        Guid projectId, IReadOnlyCollection<ResultScope> releases, CancellationToken cancellationToken)
    {
        var wanted = Versioned(releases);
        if (wanted.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var rows = await db.Database.SqlQueryRaw<WithoutStackRow>(WithoutStackSql, ResultScope.Parameters(projectId, wanted))
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.ReleaseId, row => checked((int)row.Results));
    }

    private static List<ResultScope> Versioned(IEnumerable<ResultScope> releases) =>
        releases.Where(release => !string.IsNullOrWhiteSpace(release.Version)).ToList();

    /// <summary>One statement over the releases that have both a version and a case; none when no release has.</summary>
    private async Task<IReadOnlyList<T>> OfCasesAsync<T>(
        string sql,
        Guid projectId,
        IReadOnlyCollection<ResultScope> releases,
        ILookup<Guid, Guid> cases,
        CancellationToken cancellationToken)
    {
        var wanted = Versioned(releases).Where(release => cases.Contains(release.ReleaseId)).ToList();
        if (wanted.Count == 0)
        {
            return [];
        }

        var linked = wanted
            .SelectMany(release => cases[release.ReleaseId], (release, caseId) => (release.ReleaseId, CaseId: caseId))
            .ToList();
        object[] parameters =
        [
            .. ResultScope.Parameters(projectId, wanted),
            new NpgsqlParameter<Guid[]>("linkedReleases", [.. linked.Select(link => link.ReleaseId)]),
            new NpgsqlParameter<Guid[]>("linkedCases", [.. linked.Select(link => link.CaseId)]),
        ];
        return await db.Database.SqlQueryRaw<T>(sql, parameters).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The releases asked for, one row each, with what decides which results are theirs: the stack's name in lower case and how
    /// many releases of the project hold the version. Materialized, so both are looked up once a release and not once a result.
    /// </summary>
    private const string ReleasesAsked = """
        WITH release_asked AS MATERIALIZED (
            SELECT a.release_id, a.version,
                   (SELECT lower(s.name) FROM stack s WHERE s.id = a.stack_id) AS stack_name,
                   (SELECT count(*) FROM release x WHERE x.project_id = @project AND x.version = a.version) AS holders
              FROM unnest(@releases, @stacks, @versions) AS a(release_id, stack_id, version))
        """;

    /// <summary>
    /// The results of one release, <c>w</c>: the version's text, and the stack's name compared in any case. A result naming no
    /// stack belongs to the release only when no other release of the project has that version. A result whose run is gone names
    /// no stack.
    /// </summary>
    private const string ResultsOfRelease = """
          FROM execution_fact f
          LEFT JOIN test_run r ON r.id = f.run_id
         WHERE f.project_id = @project
           AND f.release_version = w.version
           AND f.executed_at IS NOT NULL
           AND (lower(r.release_stack) = w.stack_name OR (r.release_stack IS NULL AND w.holders = 1))
        """;

    /// <summary>
    /// Each release with its cases, joined to a lateral read of its own results, so one release reads what it would read alone.
    /// </summary>
    private const string EachWithItsCases = ReleasesAsked + "\n" + """
        SELECT w.release_id AS "ReleaseId", latest.*
          FROM release_asked w
          JOIN (SELECT l.release_id, array_agg(l.case_id) AS case_ids
                  FROM unnest(@linkedReleases, @linkedCases) AS l(release_id, case_id)
                 GROUP BY l.release_id) c ON c.release_id = w.release_id
         CROSS JOIN LATERAL (
        """;

    private const string LatestPerCaseSql = EachWithItsCases + "\n" + """
        SELECT DISTINCT ON (f.case_id)
               f.case_id AS "CaseId", f.status_kind AS "StatusKind", f.counts_as_pass AS "CountsAsPass",
               f.executed_at AS "ExecutedAt", f.run_id AS "RunId", f.executed_by AS "ExecutedBy"
        """ + "\n" + ResultsOfRelease + """

           AND f.case_id = ANY(c.case_ids)
         ORDER BY f.case_id, f.executed_at DESC) latest
        """;

    private const string LatestRunSql = EachWithItsCases + "\n" + """
        SELECT f.run_id AS "RunId", r.name AS "Name", f.executed_at AS "ExecutedAt", f.executed_by AS "ExecutedBy"
        """ + "\n" + ResultsOfRelease + """

           AND r.id IS NOT NULL
           AND f.case_id = ANY(c.case_ids)
         ORDER BY f.executed_at DESC
         LIMIT 1) latest
        """;

    /// <summary>One pass over the results of the shared versions, not one a release.</summary>
    private const string WithoutStackSql = ReleasesAsked + "\n" + """
        SELECT w.release_id AS "ReleaseId", count(*) AS "Results"
          FROM release_asked w
          JOIN execution_fact f ON f.release_version = w.version
          LEFT JOIN test_run r ON r.id = f.run_id
         WHERE f.project_id = @project
           AND f.release_version = ANY(@versions)
           AND f.executed_at IS NOT NULL
           AND r.release_stack IS NULL
           AND w.holders > 1
         GROUP BY w.release_id
        """;

    private sealed record ResultRow(
        Guid ReleaseId, Guid CaseId, string StatusKind, bool CountsAsPass, DateTime ExecutedAt, Guid RunId, Guid? ExecutedBy);

    private sealed record RunRow(Guid ReleaseId, Guid RunId, string Name, DateTime ExecutedAt, Guid? ExecutedBy);

    private sealed record WithoutStackRow(Guid ReleaseId, long Results);
}

/// <summary>A release whose results are wanted: its stack by id (the stack's name is what a result names) and its version.</summary>
internal sealed record ResultScope(Guid ReleaseId, Guid StackId, string Version)
{
    public static object[] Parameters(Guid projectId, IReadOnlyCollection<ResultScope> releases) =>
    [
        new NpgsqlParameter<Guid>("project", projectId),
        new NpgsqlParameter<Guid[]>("releases", [.. releases.Select(release => release.ReleaseId)]),
        new NpgsqlParameter<Guid[]>("stacks", [.. releases.Select(release => release.StackId)]),
        new NpgsqlParameter<string[]>("versions", [.. releases.Select(release => release.Version)]),
    ];
}
