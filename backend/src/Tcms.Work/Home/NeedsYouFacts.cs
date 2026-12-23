using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Tenancy.Persistence;

namespace Tcms.Work.Home;

/// <summary>
/// What waits, read from other modules' tables by SQL (plan 049 D6). RLS is the company predicate; the project ids are the
/// second gate, and the caller has passed it. Requested reviews are read by <see cref="BoardFacts"/>.
/// </summary>
/// <remarks>
/// The state of an issue under test, the release part it reads as and whether a run's outcome still waits are Tracker's rules
/// (<c>TestStateRules</c>, <c>CutRules.PartOf</c>, <c>CountedSet</c>, <c>RunRecordingRules.IsResolved</c>) written a second
/// time here; so are the reading of an AI job's state (<c>AiJobStates</c>, <c>AiSpend</c>, <c>AiJobRules.MaxAttempts</c>)
/// and which suggestion still waits (<c>CaseSuggestionService</c>). A change to one of them has two places.
/// </remarks>
internal sealed class NeedsYouFacts(TcmsDbContext db)
{
    /// <summary>The runs an AI job gets; a lease that passes on the last one leaves the job failed.</summary>
    private const int AiJobMaxAttempts = 3;

    /// <summary>
    /// The issues each cut release of these projects lists for testing, each with the area and part it reads as, its state and
    /// whether it must pass.
    /// </summary>
    internal const string TestedSql = """
        WITH listed AS (
            SELECT r.id AS release_id, r.project_id, r.version, r.cut_at, r.production_at, s.name AS stack_name,
                   i.id AS issue_id, i.issue_key, COALESCE(i.summary, i.title) AS text, i.assignee_id, i.status_entered_at,
                   st.kind AS status_kind, a.id AS area_id, a.name AS area_name,
                   CASE WHEN i.release_part_area_id IS NOT DISTINCT FROM a.id
                             AND EXISTS (SELECT 1 FROM release_area g
                                          WHERE g.release_id = r.id AND g.area_id IS NOT DISTINCT FROM a.id
                                            AND g.part = i.release_part)
                        THEN i.release_part
                        ELSE COALESCE((SELECT min(g.part) FROM release_area g
                                        WHERE g.release_id = r.id AND g.area_id IS NOT DISTINCT FROM a.id), 1)
                   END AS part,
                   v.result, v.created_at AS judged_at,
                   (i.must_test OR EXISTS (SELECT 1 FROM issue k
                                            WHERE k.parent_id = i.id AND k.release_id = r.id
                                              AND k.release_included_at IS NOT NULL AND k.deleted_at IS NULL
                                              AND k.must_test)) AS must_test
              FROM release      r
              JOIN stack        s  ON s.id = r.stack_id
              JOIN issue        i  ON i.release_id = r.id AND i.release_included_at IS NOT NULL AND i.deleted_at IS NULL
              JOIN issue_type   t  ON t.id = i.type_id AND t.level <> 'EPIC'
              JOIN issue_status st ON st.id = i.status_id
              LEFT JOIN LATERAL (
                       SELECT cv.id, cv.name
                         FROM classification_value     cv
                         JOIN classification_dimension d ON d.id = cv.dimension_id AND d.key = 'area'
                        WHERE cv.id = i.area_id AND cv.deleted_at IS NULL
                   ) a ON true
              LEFT JOIN LATERAL (
                       SELECT c.result, c.created_at
                         FROM release_check c
                        WHERE c.release_id = r.id AND c.issue_id = i.id
                        ORDER BY c.id DESC
                        LIMIT 1
                   ) v ON true
             WHERE r.project_id = ANY(@projects)
               AND r.status = 'CUT'
               AND NOT EXISTS (SELECT 1 FROM issue p
                                WHERE p.id = i.parent_id AND p.release_id = r.id
                                  AND p.release_included_at IS NOT NULL AND p.deleted_at IS NULL)
        ),
        tested AS (
            SELECT l.*,
                   CASE WHEN l.result IS NULL OR l.result = 'CLEARED' THEN 'TO_TEST'
                        WHEN l.result = 'PASS'       THEN 'PASSED'
                        WHEN l.result = 'NOT_TESTED' THEN 'NOT_TESTED'
                        WHEN l.status_kind = 'DONE' AND l.status_entered_at > l.judged_at THEN 'RETEST'
                        ELSE 'FAILED'
                   END AS state
              FROM listed l
        )

        """;

    private const string FailedSql = TestedSql + """
        SELECT t.project_id AS "ProjectId", t.release_id AS "ReleaseId", t.issue_key AS "IssueKey", t.text AS "Text",
               t.assignee_id AS "AssigneeId", o.owner_id AS "PartOwnerId", t.state = 'RETEST' AS "Retest",
               t.judged_at AS "JudgedAt", t.status_entered_at AS "StatusEnteredAt"
          FROM tested t
          LEFT JOIN release_area o
                 ON o.release_id = t.release_id AND o.area_id IS NOT DISTINCT FROM t.area_id AND o.part = t.part
         WHERE t.state IN ('FAILED', 'RETEST')
        """;

    private const string UnownedSql = TestedSql + """
        SELECT DISTINCT t.project_id AS "ProjectId", t.release_id AS "ReleaseId", t.stack_name AS "StackName",
               t.version AS "Version", t.area_name AS "AreaName", t.part::int AS "Part", t.cut_at AS "CutAt"
          FROM tested t
          LEFT JOIN release_area o
                 ON o.release_id = t.release_id AND o.area_id IS NOT DISTINCT FROM t.area_id AND o.part = t.part
         WHERE t.state IN ('TO_TEST', 'RETEST')
           AND o.owner_id IS NULL
        """;

    private const string BlockedCloseSql = TestedSql + """
        SELECT r.project_id AS "ProjectId", r.id AS "ReleaseId", s.name AS "StackName", r.version AS "Version",
               r.production_at AS "ProductionAt"
          FROM release r
          JOIN stack   s ON s.id = r.stack_id
         WHERE r.project_id = ANY(@projects)
           AND r.status = 'CUT'
           AND r.production_at IS NOT NULL
           AND (COALESCE((SELECT c.result FROM release_check c
                           WHERE c.release_id = r.id AND c.issue_id IS NULL AND c.created_at >= r.production_at
                           ORDER BY c.id DESC
                           LIMIT 1), '') <> 'PASS'
                OR EXISTS (SELECT 1 FROM tested t
                            WHERE t.release_id = r.id AND t.must_test AND t.state <> 'PASSED'))
        """;

    /// <summary>
    /// Every issue with a suggestion of a live case it does not link yet, or a pending proposal. A sub-task tested under its
    /// parent reads as the parent's part.
    /// </summary>
    private const string CaseReviewSql = TestedSql + """
        , waiting AS (
            SELECT s.issue_id, s.created_at
              FROM issue_case_suggestion s
              JOIN test_case c ON c.id = s.case_id AND c.project_id = s.project_id AND c.deleted_at IS NULL
             WHERE s.project_id = ANY(@projects)
               AND s.status = 'PENDING'
               AND NOT EXISTS (SELECT 1 FROM issue_link l
                                WHERE l.issue_id = s.issue_id AND l.target_type = 'TEST_CASE' AND l.target_id = s.case_id)
            UNION ALL
            SELECT p.issue_id, p.created_at
              FROM ai_proposal p
             WHERE p.project_id = ANY(@projects)
               AND p.status = 'PENDING'
               AND p.issue_id IS NOT NULL
        )
        SELECT i.project_id AS "ProjectId", i.issue_key AS "IssueKey", COALESCE(i.summary, i.title) AS "Text",
               i.assignee_id AS "AssigneeId", t.release_id IS NOT NULL AS "InCutRelease", o.owner_id AS "PartOwnerId",
               w.since AS "Since"
          FROM (SELECT issue_id, min(created_at) AS since FROM waiting GROUP BY issue_id) w
          JOIN issue i ON i.id = w.issue_id AND i.deleted_at IS NULL
          LEFT JOIN tested t
                 ON t.release_id = i.release_id AND i.release_included_at IS NOT NULL
                AND t.issue_id IN (i.id, i.parent_id)
          LEFT JOIN release_area o
                 ON o.release_id = t.release_id AND o.area_id IS NOT DISTINCT FROM t.area_id AND o.part = t.part
        """;

    public async Task<IReadOnlyList<FailedIssueRow>> FailedIssuesAsync(Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<FailedIssueRow>(FailedSql, Projects(projectIds)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<UnownedPartRow>> UnownedPartsAsync(Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<UnownedPartRow>(UnownedSql, Projects(projectIds)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<BlockedCloseRow>> BlockedClosesAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<BlockedCloseRow>(BlockedCloseSql, Projects(projectIds)).ToListAsync(cancellationToken);

    /// <summary>
    /// The held outcomes of finished runs of cut releases that no later verdict or clear answered and no newer run decided: a
    /// failure is replaced only by a newer failure, and a newer "not tested" decides nothing.
    /// </summary>
    public async Task<IReadOnlyList<RunCheckRow>> RunChecksAsync(Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<RunCheckRow>(
            $"""
            SELECT run.project_id AS "ProjectId", run.release_id AS "ReleaseId", run.id AS "RunId",
                   i.issue_key AS "IssueKey", COALESCE(i.summary, i.title) AS "Text",
                   o.owner_id AS "PartOwnerId", run.started_by AS "StartedBy", run.finished_at AS "FinishedAt"
              FROM runbook_run_issue ri
              JOIN runbook_run run ON run.id = ri.run_id AND run.status = 'FINISHED'
              JOIN release     r   ON r.id = run.release_id AND r.status = 'CUT'
              JOIN issue       i   ON i.id = ri.issue_id AND i.deleted_at IS NULL
              LEFT JOIN release_area o
                     ON o.release_id = run.release_id AND o.area_id IS NOT DISTINCT FROM run.area_id AND o.part = run.part
             WHERE run.project_id = ANY({projectIds})
               AND ri.waiting IS NOT NULL
               AND NOT EXISTS (SELECT 1 FROM release_check c
                                WHERE c.release_id = run.release_id AND c.issue_id = ri.issue_id
                                  AND c.created_at > run.finished_at)
               AND NOT EXISTS (SELECT 1
                                 FROM runbook_run_issue newer
                                 JOIN runbook_run newer_run ON newer_run.id = newer.run_id AND newer_run.status = 'FINISHED'
                                WHERE newer.issue_id = ri.issue_id
                                  AND newer_run.release_id = run.release_id
                                  AND newer_run.finished_at > run.finished_at
                                  AND CASE WHEN ri.result = 'FAIL' THEN newer.result = 'FAIL'
                                           ELSE newer.result <> 'NOT_TESTED' END)
            """).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<RunAssumptionsRow>> RunAssumptionsAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<RunAssumptionsRow>(
            $"""
            SELECT run.project_id AS "ProjectId", run.release_id AS "ReleaseId", run.id AS "RunId",
                   s.name AS "StackName", r.version AS "Version", area.name AS "AreaName", run.part::int AS "Part",
                   o.owner_id AS "PartOwnerId", run.started_by AS "StartedBy", run.finished_at AS "FinishedAt",
                   open.unconfirmed AS "Unconfirmed"
              FROM runbook_run run
              JOIN release r ON r.id = run.release_id AND r.status = 'CUT'
              JOIN stack   s ON s.id = r.stack_id
              JOIN LATERAL (
                       SELECT count(*)::int AS unconfirmed
                         FROM runbook_run_assumption a
                        WHERE a.run_id = run.id AND a.confirmed_at IS NULL
                   ) open ON open.unconfirmed > 0
              LEFT JOIN classification_value area ON area.id = run.area_id
              LEFT JOIN release_area o
                     ON o.release_id = run.release_id AND o.area_id IS NOT DISTINCT FROM run.area_id AND o.part = run.part
             WHERE run.project_id = ANY({projectIds})
               AND run.status = 'FINISHED'
            """).ToListAsync(cancellationToken);

    /// <summary>The open findings, those of closed releases included.</summary>
    public async Task<IReadOnlyList<OpenFindingRow>> OpenFindingsAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<OpenFindingRow>(
            $"""
            SELECT f.project_id AS "ProjectId", f.release_id AS "ReleaseId", f.id AS "FindingId", f.kind AS "Kind",
                   f.title AS "Title", f.owner_id AS "OwnerId", f.created_at AS "CreatedAt"
              FROM release_finding f
             WHERE f.project_id = ANY({projectIds})
               AND f.status = 'OPEN'
            """).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<BlockedIssueRow>> BlockedIssuesAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<BlockedIssueRow>(
            $"""
            SELECT i.project_id AS "ProjectId", i.issue_key AS "IssueKey", COALESCE(i.summary, i.title) AS "Text",
                   i.assignee_id AS "AssigneeId", i.blocked_at AS "BlockedAt"
              FROM issue i
             WHERE i.project_id = ANY({projectIds})
               AND i.blocked_at IS NOT NULL
               AND i.deleted_at IS NULL
            """).ToListAsync(cancellationToken);

    /// <summary>No column keeps when a wait began, so it is the issue's last <c>issue.merge_waiting</c> history row.</summary>
    public async Task<IReadOnlyList<WaitingMergeRow>> WaitingMergesAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<WaitingMergeRow>(
            $"""
            SELECT i.project_id AS "ProjectId", i.issue_key AS "IssueKey", COALESCE(i.summary, i.title) AS "Text",
                   i.assignee_id AS "AssigneeId", i.merge_waiting AS "Reason",
                   COALESCE((SELECT max(e.occurred_at)
                               FROM audit_event e
                              WHERE e.project_id = i.project_id
                                AND e.action = 'issue.merge_waiting'
                                AND i.id = ANY(e.target_ids)), i.updated_at) AS "Since"
              FROM issue i
             WHERE i.project_id = ANY({projectIds})
               AND i.merge_waiting IS NOT NULL
               AND i.deleted_at IS NULL
            """).ToListAsync(cancellationToken);

    /// <summary>
    /// One row a name, however it is cased. No column keeps when a name was proposed, so it is the last sorting that the
    /// history says proposed one for the issue.
    /// </summary>
    public async Task<IReadOnlyList<ProposedAreaRow>> ProposedAreasAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<ProposedAreaRow>(
            $"""
            SELECT p.project_id AS "ProjectId", (array_agg(p.proposed_area ORDER BY p.key_seq))[1] AS "Name",
                   min(p.since) AS "Since"
              FROM (
                    SELECT i.project_id, i.proposed_area, i.key_seq,
                           COALESCE((SELECT max(e.occurred_at)
                                       FROM audit_event e
                                      WHERE e.project_id = i.project_id
                                        AND e.action = 'issue.sorted'
                                        AND e.changes->>'proposedArea' IS NOT NULL
                                        AND i.id = ANY(e.target_ids)), i.updated_at) AS since
                      FROM issue i
                     WHERE i.project_id = ANY({projectIds})
                       AND i.proposed_area IS NOT NULL
                       AND i.deleted_at IS NULL
                   ) p
             GROUP BY p.project_id, lower(p.proposed_area)
            """).ToListAsync(cancellationToken);

    /// <summary>The issues with proposed criteria or tasks nobody has decided, each with who filed its latest round.</summary>
    public async Task<IReadOnlyList<RefinementRow>> RefinementItemsAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<RefinementRow>(
            $"""
            SELECT i.project_id AS "ProjectId", i.issue_key AS "IssueKey", COALESCE(i.summary, i.title) AS "Text",
                   latest.created_by AS "FiledBy", u.kind = 'SERVER_AGENT' AS "ByServerAgent", w.since AS "Since"
              FROM (SELECT item.issue_id, min(filed.created_at) AS since
                      FROM refinement_item item
                      JOIN refinement_proposal filed ON filed.id = item.proposal_id
                     WHERE filed.project_id = ANY({projectIds})
                       AND item.status = 'PENDING'
                     GROUP BY item.issue_id) w
              JOIN LATERAL (
                       SELECT r.created_by
                         FROM refinement_proposal r
                        WHERE r.issue_id = w.issue_id
                        ORDER BY r.round DESC
                        LIMIT 1
                   ) latest ON true
              JOIN app_user u ON u.id = latest.created_by
              JOIN issue    i ON i.id = w.issue_id AND i.deleted_at IS NULL
            """).ToListAsync(cancellationToken);

    /// <summary>
    /// The issues whose latest round asks something that no person has commented after: a comment a token wrote, an
    /// assistant's among them, answers nothing.
    /// </summary>
    public async Task<IReadOnlyList<RefinementRow>> RefinementQuestionsAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<RefinementRow>(
            $"""
            SELECT i.project_id AS "ProjectId", i.issue_key AS "IssueKey", COALESCE(i.summary, i.title) AS "Text",
                   latest.created_by AS "FiledBy", u.kind = 'SERVER_AGENT' AS "ByServerAgent",
                   latest.created_at AS "Since"
              FROM (SELECT DISTINCT ON (r.issue_id) r.issue_id, r.created_by, r.created_at, r.questions
                      FROM refinement_proposal r
                     WHERE r.project_id = ANY({projectIds})
                     ORDER BY r.issue_id, r.round DESC) latest
              JOIN app_user u ON u.id = latest.created_by
              JOIN issue    i ON i.id = latest.issue_id AND i.deleted_at IS NULL
             WHERE jsonb_array_length(latest.questions) > 0
               AND NOT EXISTS (SELECT 1 FROM audit_event e
                                WHERE e.project_id = i.project_id
                                  AND e.action = 'issue.commented'
                                  AND e.actor_token_id IS NULL
                                  AND e.occurred_at > latest.created_at
                                  AND i.id = ANY(e.target_ids))
            """).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CaseReviewRow>> CaseReviewsAsync(Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQueryRaw<CaseReviewRow>(CaseReviewSql, Projects(projectIds)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CaseProposalsRow>> CaseProposalsAsync(
        Guid[] projectIds, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<CaseProposalsRow>(
            $"""
            SELECT p.project_id AS "ProjectId", (array_agg(p.title ORDER BY p.created_at, p.id))[1] AS "Title",
                   count(*)::int AS "Waiting", min(p.created_at) AS "Since"
              FROM ai_proposal p
             WHERE p.project_id = ANY({projectIds})
               AND p.status = 'PENDING'
               AND p.issue_id IS NULL
             GROUP BY p.project_id
            """).ToListAsync(cancellationToken);

    /// <summary>
    /// The jobs that have not started, those whose lease passed with a run still to come among them: every one the server
    /// agent may run, and of those only a person can, the reader's own.
    /// </summary>
    public async Task<IReadOnlyList<PendingAiJobsRow>> PendingAiJobsAsync(
        Guid[] projectIds, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var month = new DateOnly(now.UtcDateTime.Year, now.UtcDateTime.Month, 1);
        return await db.Database.SqlQuery<PendingAiJobsRow>(
            $"""
            SELECT j.project_id AS "ProjectId", j.unattended AS "Unattended",
                   (array_agg(j.title ORDER BY j.created_at, j.id))[1] AS "Title", count(*)::int AS "Jobs",
                   min(j.created_at) AS "Since", a.enabled AS "AgentEnabled",
                   a.key_refused_at IS NOT NULL AS "KeyRefused", spent.tokens AS "TokensThisMonth",
                   a.monthly_token_budget AS "MonthlyTokenBudget"
              FROM ai_job j
              LEFT JOIN server_agent a ON a.project_id = j.project_id
              LEFT JOIN LATERAL (
                       SELECT COALESCE(sum(s.input_tokens + s.output_tokens), 0)::bigint AS tokens
                         FROM ai_job s
                        WHERE s.project_id = a.project_id AND s.server_agent_tokens_month = {month}
                   ) spent ON true
             WHERE j.project_id = ANY({projectIds})
               AND (j.status = 'PENDING'
                    OR (j.status = 'RUNNING' AND j.lease_until <= {now} AND j.attempts < {AiJobMaxAttempts}))
               AND (j.unattended OR j.requested_by = {userId})
             GROUP BY j.project_id, j.unattended, a.id, a.enabled, a.key_refused_at, a.monthly_token_budget, spent.tokens
            """).ToListAsync(cancellationToken);
    }

    /// <summary>The jobs that failed at or after <paramref name="from"/>, a lease that passed on the last run among them.</summary>
    public async Task<IReadOnlyList<FailedAiJobRow>> FailedAiJobsAsync(
        Guid[] projectIds, DateTimeOffset from, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<FailedAiJobRow>(
            $"""
            SELECT j.project_id AS "ProjectId", j.requested_by AS "RequestedBy", j.title AS "Title",
                   COALESCE(j.finished_at, j.lease_until) AS "FailedAt"
              FROM ai_job j
             WHERE j.project_id = ANY({projectIds})
               AND (j.status = 'FAILED'
                    OR (j.status = 'RUNNING' AND j.lease_until <= {now} AND j.attempts >= {AiJobMaxAttempts}))
               AND COALESCE(j.finished_at, j.lease_until) >= {from}
            """).ToListAsync(cancellationToken);

    private static NpgsqlParameter<Guid[]> Projects(Guid[] projectIds) => new("projects", projectIds);
}
