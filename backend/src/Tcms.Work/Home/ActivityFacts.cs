using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Tenancy.Persistence;
using Tcms.Work.Persistence;

namespace Tcms.Work.Home;

/// <summary>
/// What is in progress and what was done, read from other modules' tables by SQL (plan 049 D6), and the digests, which are
/// this module's. RLS is the company predicate; the project ids are the second gate, and the caller has passed it.
/// </summary>
/// <remarks>Only work is read: no settings, people, role or token action is named here.</remarks>
internal sealed class ActivityFacts(TcmsDbContext db)
{
    /// <summary>
    /// The releases cut and not closed. Failed counts what reads Failed; what is ready to re-test is still to test.
    /// </summary>
    private const string ReleasesSql = NeedsYouFacts.TestedSql + """
        SELECT r.id AS "ReleaseId", r.project_id AS "ProjectId", s.name AS "StackName", r.version AS "Version",
               r.production_at IS NOT NULL AS "InProduction",
               (count(*) FILTER (WHERE t.state = 'PASSED'))::int AS "Passed",
               (count(*) FILTER (WHERE t.state = 'FAILED'))::int AS "Failed",
               (count(*) FILTER (WHERE t.state IN ('TO_TEST', 'RETEST')))::int AS "ToTest"
          FROM release r
          JOIN stack   s ON s.id = r.stack_id
          LEFT JOIN tested t ON t.release_id = r.id
         WHERE r.project_id = ANY(@projects)
           AND r.status = 'CUT'
         GROUP BY r.id, s.name
         ORDER BY r.cut_at, r.id
        """;

    /// <summary>
    /// Everything finished since <c>@from</c>, newest first. A release no person cut or closed, an imported one, is nobody's
    /// work and is left out. The actor of every kind but a finished issue is its history row's.
    /// </summary>
    private const string DoneSql = """
        WITH done AS (
            SELECT 'ISSUE_DONE' AS kind, i.project_id, i.status_entered_at AS at, i.id AS subject_id,
                   COALESCE(i.summary, i.title) AS title, NULL::text AS stack_name, NULL::text AS version,
                   NULL::text AS area_name, NULL::int AS part, i.id AS issue_id, i.issue_key, NULL::uuid AS release_id,
                   NULL::uuid AS run_id, NULL::uuid AS test_run_id, NULL::uuid AS finding_id, NULL::text AS action,
                   NULL::uuid AS target_id, NULL::uuid AS by_user_id
              FROM issue        i
              JOIN issue_type   t  ON t.id = i.type_id AND t.level <> 'EPIC'
              JOIN issue_status st ON st.id = i.status_id AND st.role = 'DONE'
             WHERE i.project_id = ANY(@projects) AND i.deleted_at IS NULL AND i.status_entered_at >= @from
            UNION ALL
            SELECT 'RELEASE_CUT', r.project_id, r.cut_at, r.id, '', s.name, r.version, NULL, NULL, NULL, NULL, r.id,
                   NULL, NULL, NULL, 'release.cut', r.id, r.cut_by
              FROM release r
              JOIN stack   s ON s.id = r.stack_id
             WHERE r.project_id = ANY(@projects) AND r.cut_by IS NOT NULL AND r.cut_at >= @from
            UNION ALL
            SELECT 'RELEASE_CLOSED', r.project_id, r.closed_at, r.id, '', s.name, r.version, NULL, NULL, NULL, NULL, r.id,
                   NULL, NULL, NULL, 'release.closed', r.id, r.closed_by
              FROM release r
              JOIN stack   s ON s.id = r.stack_id
             WHERE r.project_id = ANY(@projects) AND r.closed_by IS NOT NULL AND r.closed_at >= @from
            UNION ALL
            SELECT 'RUNBOOK_RUN', run.project_id, run.finished_at, run.id, '', s.name, r.version, area.name,
                   run.part::int, NULL, NULL, run.release_id, run.id, NULL, NULL, 'release.run_finished', run.release_id,
                   run.started_by
              FROM runbook_run run
              JOIN release r ON r.id = run.release_id
              JOIN stack   s ON s.id = r.stack_id
              LEFT JOIN classification_value area ON area.id = run.area_id
             WHERE run.project_id = ANY(@projects) AND run.status = 'FINISHED' AND run.finished_at >= @from
            UNION ALL
            SELECT 'TEST_RUN', tr.project_id, tr.completed_at, tr.id, tr.name, NULL, NULL, NULL, NULL, NULL, NULL, NULL,
                   NULL, tr.id, NULL, 'run.closed', tr.id, COALESCE(tr.updated_by, tr.created_by)
              FROM test_run tr
             WHERE tr.project_id = ANY(@projects) AND tr.status = 'COMPLETED' AND tr.deleted_at IS NULL
               AND tr.completed_at >= @from
            UNION ALL
            SELECT 'FINDING_LOGGED', f.project_id, f.verified_at, f.id, f.title, NULL, NULL, NULL, NULL, NULL, NULL,
                   f.release_id, NULL, NULL, f.id, 'release.finding_logged', f.release_id, f.verified_by
              FROM release_finding f
             WHERE f.project_id = ANY(@projects) AND f.status = 'LOGGED' AND f.verified_at >= @from
        ),
        page AS (
            SELECT d.*, (count(*) OVER ())::int AS total
              FROM done d
             ORDER BY d.at DESC, d.subject_id DESC, d.kind
             LIMIT @limit
        )
        SELECT p.kind AS "Kind", p.project_id AS "ProjectId", p.at AS "At", p.title AS "Title",
               p.stack_name AS "StackName", p.version AS "Version", p.area_name AS "AreaName", p.part AS "Part",
               p.issue_id AS "IssueId", p.issue_key AS "IssueKey", p.release_id AS "ReleaseId", p.run_id AS "RunId",
               p.test_run_id AS "TestRunId", p.finding_id AS "FindingId", p.total AS "Total",
               u.id AS "UserId", e.actor_token_id AS "TokenId", u.kind AS "UserKind", t.purpose AS "TokenPurpose",
               t.role_id AS "TokenRoleId"
          FROM page p
          LEFT JOIN LATERAL (
                   SELECT a.id, a.actor_user_id, a.actor_token_id
                     FROM audit_event a
                    WHERE a.action = p.action
                      AND a.target_ids @> ARRAY[p.target_id]
                      AND (p.run_id IS NULL OR a.changes->>'runId' = p.run_id::text)
                      AND (p.finding_id IS NULL OR a.changes->>'findingId' = p.finding_id::text)
                    ORDER BY a.occurred_at DESC, a.id DESC
                    LIMIT 1
               ) e ON true
          LEFT JOIN app_user  u ON u.id = CASE WHEN e.id IS NULL THEN p.by_user_id ELSE e.actor_user_id END
          LEFT JOIN api_token t ON t.id = e.actor_token_id
         ORDER BY p.at DESC, p.subject_id DESC, p.kind
        """;

    public async Task<IReadOnlyList<ProgressIssueRow>> IssuesInProgressAsync(
        Guid[] projectIds, int limit, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<ProgressIssueRow>(
            $"""
            SELECT i.project_id AS "ProjectId", i.issue_key AS "IssueKey", i.title AS "Title", i.summary AS "Summary",
                   i.assignee_id AS "AssigneeId", i.blocked_at IS NOT NULL AS "Blocked", st.role AS "Role",
                   (count(*) OVER ())::int AS "Total"
              FROM issue        i
              JOIN issue_status st ON st.id = i.status_id AND st.role IN ('WORKING', 'IN_REVIEW')
             WHERE i.project_id = ANY({projectIds})
               AND i.deleted_at IS NULL
             ORDER BY i.status_entered_at DESC, i.id DESC
             LIMIT {limit}
            """).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProgressReleaseRow>> ReleasesBeingTestedAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<ProgressReleaseRow>(ReleasesSql, new NpgsqlParameter<Guid[]>("projects", projectIds))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ProgressRunRow>> RunningRunsAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<ProgressRunRow>(
            $"""
            SELECT run.id AS "RunId", run.release_id AS "ReleaseId", run.project_id AS "ProjectId", area.name AS "AreaName",
                   run.part::int AS "Part", run.started_by AS "StartedBy", run.started_at AS "StartedAt"
              FROM runbook_run run
              LEFT JOIN classification_value area ON area.id = run.area_id
             WHERE run.project_id = ANY({projectIds})
               AND run.status = 'RUNNING'
             ORDER BY run.started_at, run.id
            """).ToListAsync(cancellationToken);

    /// <summary>The AI jobs whose lease has not passed.</summary>
    public async Task<int> RunningAiJobsAsync(Guid[] projectIds, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<int>(
            $"""
            SELECT count(*)::int AS "Value"
              FROM ai_job j
             WHERE j.project_id = ANY({projectIds})
               AND j.status = 'RUNNING'
               AND j.lease_until > {now}
            """).SingleAsync(cancellationToken);

    public async Task<IReadOnlyList<DoneRow>> DoneAsync(
        Guid[] projectIds, DateTimeOffset from, int limit, CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<DoneRow>(
                DoneSql,
                new NpgsqlParameter<Guid[]>("projects", projectIds),
                new NpgsqlParameter<DateTimeOffset>("from", from),
                new NpgsqlParameter<int>("limit", limit))
            .ToListAsync(cancellationToken);

    /// <summary>The whole history of these issues, oldest first, one row for each issue a history row names.</summary>
    public async Task<IReadOnlyList<IssueAuditRow>> IssueHistoryAsync(Guid[] issueIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<IssueAuditRow>(
            $"""
            SELECT x.issue_id AS "IssueId", e.occurred_at AS "OccurredAt", e.action AS "Action",
                   e.actor_user_id AS "UserId", e.actor_token_id AS "TokenId", u.kind AS "UserKind",
                   t.purpose AS "TokenPurpose", t.role_id AS "TokenRoleId"
              FROM unnest({issueIds}) AS x(issue_id)
              JOIN audit_event e ON e.target_type = 'issue' AND e.target_ids @> ARRAY[x.issue_id]
              LEFT JOIN app_user  u ON u.id = e.actor_user_id
              LEFT JOIN api_token t ON t.id = e.actor_token_id
             ORDER BY e.occurred_at, e.id
            """).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AiWorkRow>> FinishedAiWorkAsync(
        Guid[] projectIds, DateTimeOffset from, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<AiWorkRow>(
            $"""
            SELECT j.project_id AS "ProjectId", j.kind AS "JobKind", count(*)::int AS "Jobs"
              FROM ai_job j
             WHERE j.project_id = ANY({projectIds})
               AND j.status = 'DONE'
               AND j.finished_at >= {from}
             GROUP BY j.project_id, j.kind
            """).ToListAsync(cancellationToken);

    /// <summary>The digest of each of these projects that was written after <paramref name="writtenAfter"/>.</summary>
    public async Task<IReadOnlyList<ProjectDigest>> DigestsAsync(
        Guid[] projectIds, DateTimeOffset writtenAfter, CancellationToken cancellationToken)
    {
        var after = writtenAfter.UtcDateTime;
        return await db.Set<ProjectDigest>()
            .AsNoTracking()
            .Where(digest => projectIds.Contains(digest.ProjectId) && digest.WrittenAt > after)
            .ToListAsync(cancellationToken);
    }
}
