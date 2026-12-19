using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting.Analytics;

/// <summary>
/// The Java <c>DeliveryFacts</c>: the only file of <c>Tcms.Reporting</c> that names <c>issue_fact</c> or <c>release</c>, both of
/// which <c>tracker</c> owns and writes (<c>ReportingReadsAndNeverWritesTests</c>).
/// </summary>
/// <remarks>
/// Every <c>issue_fact</c> arm carries <c>deleted_at IS NULL</c>: the row mirrors the deletion so that a closed period's figures
/// do not move when somebody tidies the backlog. The counted set of a release is the release readiness page's: story-level issues
/// whose type counts toward completion.
/// </remarks>
internal sealed class DeliveryFacts(TcmsDbContext db) : IDeliveryFacts
{
    public async Task<ReleaseBaseline?> ReleaseAsync(Guid projectId, Guid releaseId, CancellationToken cancellationToken)
    {
        // DeliveryFacts.java:99
        var rows = await db.Database.SqlQuery<ReleaseBaseline>($"""
            SELECT r.id AS "ReleaseId", r.version AS "Version", r.created_at AS "CreatedAt"
              FROM release r
             WHERE r.id = {releaseId}
               AND r.project_id = {projectId}
            """).ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }

    public async Task<IReadOnlyList<ReleaseIssue>> ReleaseScopeAsync(
        Guid projectId, Guid releaseId, CancellationToken cancellationToken) =>
        // DeliveryFacts.java:118
        await db.Database.SqlQuery<ReleaseIssue>($"""
            SELECT f.release_assigned_at AS "AssignedAt", f.done_at AS "DoneAt"
              FROM issue_fact f
             WHERE f.project_id = {projectId}
               AND f.release_id = {releaseId}
               AND f.deleted_at IS NULL
               AND f.type_level = 'STORY' AND f.counts_toward_completion
            """).ToListAsync(cancellationToken);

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
