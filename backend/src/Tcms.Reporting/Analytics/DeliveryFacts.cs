using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting.Analytics;

/// <summary>
/// The Java <c>DeliveryFacts</c>: the only file of <c>Tcms.Reporting</c> that names <c>issue_fact</c> or <c>release</c>, both of
/// which <c>tracker</c> owns and writes (<c>ReportingReadsAndNeverWritesTests</c>).
/// </summary>
/// <remarks>
/// Every <c>issue_fact</c> arm carries <c>deleted_at IS NULL</c>: the row mirrors the deletion so that a closed period's figures
/// do not move when somebody tidies the backlog. The counted set of a release is the release readiness page's, as one predicate
/// text: every non-epic issue whose release is this one and whose parent is not in it. The marked region is
/// <c>Tcms.Tracker.Releases.CountedSet</c>'s, byte for byte, and a test holds the two equal (plan 036 D11).
/// </remarks>
internal sealed class DeliveryFacts(TcmsDbContext db) : IDeliveryFacts
{
    // ---- BEGIN SHARED COUNTED SET ----
    internal const string Predicate = """
        FROM issue_row c
        LEFT JOIN issue_row p
               ON p.id = c.parent_id AND p.release_id = c.release_id AND p.deleted_at IS NULL
        WHERE c.project_id = @project
          AND c.release_id = @release
          AND c.deleted_at IS NULL
          AND NOT c.is_epic
          AND p.id IS NULL
        """;
    // ---- END SHARED COUNTED SET ----

    private const string ScopeSql = """
        WITH issue_row AS NOT MATERIALIZED (
            SELECT f.issue_id AS id, f.project_id, f.release_id, f.parent_id, f.deleted_at,
                   f.release_assigned_at, f.release_included_at,
                   f.type_level = 'EPIC' AS is_epic
              FROM issue_fact f)
        SELECT c.release_assigned_at AS "AssignedAt", c.release_included_at AS "IncludedAt"
        """ + "\n" + Predicate;

    public async Task<ReleaseBaseline?> ReleaseAsync(Guid projectId, Guid releaseId, CancellationToken cancellationToken)
    {
        // DeliveryFacts.java:99
        var rows = await db.Database.SqlQuery<ReleaseBaseline>($"""
            SELECT r.id AS "ReleaseId", r.version AS "Version", r.created_at AS "CreatedAt", r.status = 'CLOSED' AS "Closed"
              FROM release r
             WHERE r.id = {releaseId}
               AND r.project_id = {projectId}
            """).ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }

    public async Task<IReadOnlyList<ReleaseIssue>> ReleaseScopeAsync(
        Guid projectId, Guid releaseId, CancellationToken cancellationToken) =>
        // DeliveryFacts.java:118, over the counted set of plan 036
        await db.Database.SqlQueryRaw<ReleaseIssue>(
            ScopeSql,
            new NpgsqlParameter<Guid>("project", projectId),
            new NpgsqlParameter<Guid>("release", releaseId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CompletedIssue>> CompletedSinceAsync(
        Guid projectId, DateTimeOffset since, CancellationToken cancellationToken) =>
        // DeliveryFacts.java:155
        await db.Database.SqlQuery<CompletedIssue>($"""
            SELECT f.type_name AS "TypeName",
                   EXTRACT(EPOCH FROM (f.done_at - f.created_at)) / 86400.0 AS "ElapsedDays"
              FROM issue_fact f
             WHERE f.project_id = {projectId}
               AND f.deleted_at IS NULL
               AND f.done_at IS NOT NULL
               AND f.done_at >= {since}
             ORDER BY f.type_name
            """).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<FlowIssue>> FlowPopulationAsync(
        Guid projectId, DateTimeOffset createdBefore, CancellationToken cancellationToken) =>
        // DeliveryFacts.java:185
        await db.Database.SqlQuery<FlowIssue>($"""
            SELECT f.created_at AS "CreatedAt", f.status_entered_at AS "StatusEnteredAt",
                   f.done_at AS "DoneAt", f.status_kind AS "StatusKind"
              FROM issue_fact f
             WHERE f.project_id = {projectId}
               AND f.deleted_at IS NULL
               AND f.created_at < {createdBefore}
            """).ToListAsync(cancellationToken);
}
