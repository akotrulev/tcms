using Microsoft.EntityFrameworkCore;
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
    /// The latest result of each case <em>against this version</em>, by case id: readiness is this statement. Matched on the
    /// version's text, and the latest rather than the best, so a failure nobody re-ran is a failure.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, VersionResult>> LatestPerCaseForVersionAsync(
        Guid projectId, string version, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        if (caseIds.Count == 0 || string.IsNullOrWhiteSpace(version))
        {
            return new Dictionary<Guid, VersionResult>();
        }

        var wanted = caseIds.ToArray();

        // backend/src/main/java/com/tcms/tracker/release/ReleaseFacts.java:205
        var rows = await db.Database.SqlQuery<VersionResult>(
            $"""
            SELECT DISTINCT ON (f.case_id)
                   f.case_id AS "CaseId", f.status_kind AS "StatusKind", f.counts_as_pass AS "CountsAsPass",
                   f.executed_at AS "ExecutedAt", f.run_id AS "RunId", f.executed_by AS "ExecutedBy"
              FROM execution_fact f
             WHERE f.project_id = {projectId}
               AND f.release_version = {version}
               AND f.executed_at IS NOT NULL
               AND f.case_id = ANY({wanted})
             ORDER BY f.case_id, f.executed_at DESC
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.CaseId);
    }

    /// <summary>The newest execution of these cases against this version and its run, or null when none has run.</summary>
    public async Task<RunRef?> LatestRunForVersionAsync(
        Guid projectId, string version, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        if (caseIds.Count == 0 || string.IsNullOrWhiteSpace(version))
        {
            return null;
        }

        var wanted = caseIds.ToArray();

        // backend/src/main/java/com/tcms/tracker/release/ReleaseFacts.java:222
        var rows = await db.Database.SqlQuery<RunRef>(
            $"""
            SELECT f.run_id AS "RunId", r.name AS "Name", f.executed_at AS "ExecutedAt", f.executed_by AS "ExecutedBy"
              FROM execution_fact f
              JOIN test_run r ON r.id = f.run_id
             WHERE f.project_id = {projectId}
               AND f.release_version = {version}
               AND f.executed_at IS NOT NULL
               AND f.case_id = ANY({wanted})
             ORDER BY f.executed_at DESC
             LIMIT 1
            """).ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }
}
