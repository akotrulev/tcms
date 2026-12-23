using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Work;

/// <summary>
/// The one place in this module that names another module's table (the Java <c>BoardFacts</c>): the SQL is the Java's,
/// with the columns named for their rows and <c>IN (:projectIds)</c> spelled <c>= ANY</c>. RLS is the company predicate;
/// the project ids are the second gate, and the caller has passed it.
/// </summary>
internal sealed class BoardFacts(TcmsDbContext db)
{
    /// <summary>The issues still open in these projects. An epic's kind is derived from its counted children.</summary>
    public async Task<IReadOnlyList<AssignedIssue>> AssignedIssuesAsync(Guid[] projectIds, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/work/BoardFacts.java:168
        await db.Database.SqlQuery<AssignedIssue>(
            $"""
            SELECT f.id AS "IssueId", f.project_id AS "ProjectId", f.issue_key AS "IssueKey", f.title AS "Title",
                   f.description AS "Description",
                   f.type_level AS "TypeLevel", f.status_id AS "StatusId",
                   COALESCE(ds.name, f.status_name) AS "StatusName", f.derived_kind AS "StatusKind",
                   f.priority AS "Priority", f.due_date AS "DueDate", f.assignee_id AS "AssigneeId"
              FROM (
                    SELECT i.id, i.project_id, i.issue_key, i.title, i.description,
                           t.level AS type_level, i.status_id, s.name AS status_name,
                           CASE WHEN t.level <> 'EPIC'             THEN s.kind
                                WHEN COALESCE(kids.counted, 0) = 0 THEN 'NOT_STARTED'
                                WHEN kids.done = kids.counted      THEN 'DONE'
                                WHEN kids.fresh = kids.counted     THEN 'NOT_STARTED'
                                ELSE 'IN_PROGRESS'
                           END AS derived_kind,
                           i.priority, i.due_date, i.assignee_id, i.key_seq
                      FROM issue        i
                      JOIN issue_type   t ON t.id = i.type_id
                      JOIN issue_status s ON s.id = i.status_id
                      LEFT JOIN LATERAL (
                               SELECT count(*)                                        AS counted,
                                      count(*) FILTER (WHERE cs.kind = 'DONE')        AS done,
                                      count(*) FILTER (WHERE cs.kind = 'NOT_STARTED') AS fresh
                                 FROM issue        c
                                 JOIN issue_type   ct ON ct.id = c.type_id
                                 JOIN issue_status cs ON cs.id = c.status_id
                                WHERE c.parent_id = i.id
                                  AND c.deleted_at IS NULL
                                  AND ct.counts_toward_completion
                           ) kids ON t.level = 'EPIC'
                     WHERE i.project_id = ANY({projectIds})
                       AND i.deleted_at IS NULL
                   ) f
              LEFT JOIN LATERAL (
                       SELECT ps.name
                         FROM issue_status ps
                        WHERE ps.project_id = f.project_id
                          AND ps.kind = f.derived_kind
                        ORDER BY ps."position"
                        LIMIT 1
                   ) ds ON f.type_level = 'EPIC'
             WHERE f.derived_kind <> 'DONE'
             ORDER BY f.key_seq
            """).ToListAsync(cancellationToken);

    /// <summary>Every legal move in these projects' workflows, ordered by the destination's position.</summary>
    public async Task<IReadOnlyList<LegalMove>> LegalMovesAsync(Guid[] projectIds, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/work/BoardFacts.java:261
        await db.Database.SqlQuery<LegalMove>(
            $"""
            SELECT t.from_status_id AS "FromStatusId", s.id AS "ToStatusId", s.name AS "ToName", s.kind AS "ToKind",
                   s."position" AS "ToPosition", s.role AS "ToRole"
              FROM issue_transition t
              JOIN issue_status s ON s.id = t.to_status_id
             WHERE t.project_id = ANY({projectIds})
             ORDER BY s."position", s.name
            """).ToListAsync(cancellationToken);

    /// <summary>Unrecorded executions of live cases, in runs that are still going.</summary>
    public async Task<IReadOnlyList<AssignedExecution>> AssignedExecutionsAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/work/BoardFacts.java:330
        await db.Database.SqlQuery<AssignedExecution>(
            $"""
            SELECT e.id AS "ExecutionId", e.project_id AS "ProjectId", c.key AS "CaseKey", c.title AS "CaseTitle",
                   r.name AS "RunName", e.assignee_id AS "AssigneeId"
              FROM test_execution e
              JOIN test_run r  ON r.id = e.run_id
              JOIN test_case c ON c.id = e.case_id AND c.deleted_at IS NULL
             WHERE e.project_id = ANY({projectIds})
               AND e.status_id IS NULL
               AND r.status = 'IN_PROGRESS'
               AND r.deleted_at IS NULL
             ORDER BY c.key_seq
            """).ToListAsync(cancellationToken);

    /// <summary>
    /// Review requests nobody has answered, one row per review, person and asker, with when that asker first named them: a
    /// team is expanded at read time, and a review whose subject is soft-deleted is left out. The boards and Home read it.
    /// </summary>
    public async Task<IReadOnlyList<PendingReview>> PendingReviewsAsync(Guid[] projectIds, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/work/BoardFacts.java:435
        await db.Database.SqlQuery<PendingReview>(
            $"""
            WITH asked AS (
                SELECT review_id, reviewer_id, assigned_by, min(assigned_at) AS asked_at
                  FROM (
                        SELECT a.review_id, a.assignee_user_id AS reviewer_id, a.assigned_by, a.assigned_at
                          FROM review_assignment a
                         WHERE a.assignee_user_id IS NOT NULL
                        UNION ALL
                        SELECT a.review_id, m.user_id, a.assigned_by, a.assigned_at
                          FROM review_assignment a
                          JOIN team_membership m ON m.team_id = a.assignee_team_id
                         WHERE a.assignee_team_id IS NOT NULL
                       ) named
                 GROUP BY review_id, reviewer_id, assigned_by
            )
            SELECT r.id AS "ReviewId", r.project_id AS "ProjectId", r.subject_type AS "SubjectType",
                   r.subject_id AS "SubjectId",
                   COALESCE(c.key, s.key, p.key) AS "SubjectKey",
                   COALESCE(c.title, s.name, p.name) AS "SubjectTitle",
                   asked.reviewer_id AS "ReviewerId", asked.assigned_by AS "RequestedBy", asked.asked_at AS "AskedAt"
              FROM review r
              JOIN asked ON asked.review_id = r.id
              LEFT JOIN test_case c ON r.subject_type = 'CASE'
                                   AND c.id = r.subject_id AND c.deleted_at IS NULL
              LEFT JOIN suite s     ON r.subject_type = 'SUITE'
                                   AND s.id = r.subject_id AND s.deleted_at IS NULL
              LEFT JOIN test_plan p ON r.subject_type = 'PLAN'
                                   AND p.id = r.subject_id AND p.deleted_at IS NULL
             WHERE r.project_id = ANY({projectIds})
               AND r.state = 'IN_REVIEW'
               AND COALESCE(c.id, s.id, p.id) IS NOT NULL
               AND NOT EXISTS (SELECT 1 FROM review_participation v
                                WHERE v.review_id = r.id
                                  AND v.user_id = asked.reviewer_id)
             ORDER BY r.created_at, r.id, asked.reviewer_id
            """).ToListAsync(cancellationToken);

    /// <summary>The direct members of one team: a parent team does not inherit its children's.</summary>
    public async Task<IReadOnlySet<Guid>> TeamMembersAsync(Guid teamId, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/work/BoardFacts.java:521
        (await db.Database.SqlQuery<Guid>(
            $"""
            SELECT m.user_id AS "Value"
              FROM team_membership m
             WHERE m.team_id = {teamId}
            """).ToListAsync(cancellationToken)).ToHashSet();

    /// <summary>Live cases with at least one health signal raised.</summary>
    public async Task<IReadOnlyList<FlaggedCase>> CasesNeedingAttentionAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/work/BoardFacts.java:590
        await db.Database.SqlQuery<FlaggedCase>(
            $"""
            SELECT c.id AS "CaseId", c.project_id AS "ProjectId", c.key AS "CaseKey", c.title AS "CaseTitle",
                   c.owner_id AS "OwnerId",
                   ARRAY_REMOVE(ARRAY[
                       CASE WHEN h.outdated_spec_changed THEN 'OUTDATED_SPEC_CHANGED' END,
                       CASE WHEN h.stale_approval        THEN 'STALE_APPROVAL'        END,
                       CASE WHEN h.condition_drift       THEN 'CONDITION_DRIFT'       END,
                       CASE WHEN h.stale_automation      THEN 'STALE_AUTOMATION'      END,
                       CASE WHEN h.never_executed        THEN 'NEVER_EXECUTED'        END,
                       CASE WHEN h.long_unexecuted       THEN 'LONG_UNEXECUTED'       END,
                       CASE WHEN h.unlinked              THEN 'UNLINKED'              END,
                       CASE WHEN h.failing_repeatedly    THEN 'FAILING_REPEATEDLY'    END,
                       CASE WHEN h.orphaned              THEN 'ORPHANED'              END
                   ], NULL) AS "Signals"
              FROM case_health h
              JOIN test_case c ON c.id = h.case_id AND c.deleted_at IS NULL
             WHERE h.project_id = ANY({projectIds})
               AND (h.outdated_spec_changed OR h.stale_approval OR h.condition_drift
                    OR h.stale_automation OR h.never_executed OR h.long_unexecuted
                    OR h.unlinked OR h.failing_repeatedly OR h.orphaned)
             ORDER BY c.key_seq
            """).ToListAsync(cancellationToken);

    /// <summary>Live cases whose flake row carries a quarantine.</summary>
    public async Task<IReadOnlyList<QuarantinedCase>> QuarantinedCasesAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/work/BoardFacts.java:687
        await db.Database.SqlQuery<QuarantinedCase>(
            $"""
            SELECT c.id AS "CaseId", c.project_id AS "ProjectId", c.key AS "CaseKey", c.title AS "CaseTitle",
                   c.owner_id AS "OwnerId",
                   f.quarantined_by AS "QuarantinedBy", f.quarantine_reason AS "Reason"
              FROM case_flake f
              JOIN test_case c ON c.id = f.case_id AND c.deleted_at IS NULL
             WHERE f.project_id = ANY({projectIds})
               AND f.quarantined
             ORDER BY c.key_seq
            """).ToListAsync(cancellationToken);
}
