using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Work.Home;

/// <summary>
/// The changes one actor made to one project's issues in one week (its Monday, UTC): how many, and how many of them the
/// last 30 days and the project's baseline window hold.
/// </summary>
internal sealed record ShareRow(
    Guid ProjectId, Guid? UserId, Guid? TokenId, string? UserKind, string? TokenPurpose, Guid? TokenRoleId, DateOnly Week,
    int Changes, int Recent, int Baseline)
{
    public ChangeActor ToActor() => new(UserId, TokenId, UserKind, TokenPurpose, TokenRoleId);
}

/// <summary>
/// The changes of issues, counted in the database from the audit trail (plan 049 D6). RLS is the company predicate; the
/// project ids are the second gate, and the caller has passed it.
/// </summary>
internal sealed class ShareFacts(TcmsDbContext db)
{
    /// <summary>
    /// One change is one issue, instant, user and token: a bulk row counts once for each issue it names, and the history rows
    /// that changed nothing count for none.
    /// </summary>
    /// <param name="projectIds">The projects to count; each has its baseline window at the same position of the next two.</param>
    /// <param name="since">The oldest change to count outside a baseline window.</param>
    /// <param name="recentSince">Where the last 30 days start.</param>
    public async Task<IReadOnlyList<ShareRow>> ChangesAsync(
        Guid[] projectIds, DateTimeOffset[] baselineFrom, DateTimeOffset[] baselineUntil, DateTimeOffset since,
        DateTimeOffset recentSince, CancellationToken cancellationToken)
    {
        var notChanges = ActorRules.NotChanges;
        return await db.Database.SqlQuery<ShareRow>(
            $"""
            WITH change AS (
                SELECT DISTINCT a.project_id, x.issue_id, a.occurred_at, a.actor_user_id, a.actor_token_id,
                       p.baseline_from, p.baseline_until
                  FROM unnest({projectIds}, {baselineFrom}, {baselineUntil}) AS p(project_id, baseline_from, baseline_until)
                  JOIN audit_event a ON a.project_id = p.project_id
                 CROSS JOIN LATERAL unnest(a.target_ids) AS x(issue_id)
                 WHERE a.target_type = 'issue'
                   AND a.action <> ALL({notChanges})
                   AND (a.occurred_at >= {since}
                        OR (a.occurred_at >= p.baseline_from AND a.occurred_at < p.baseline_until))
            )
            SELECT c.project_id AS "ProjectId", c.actor_user_id AS "UserId", c.actor_token_id AS "TokenId",
                   u.kind AS "UserKind", t.purpose AS "TokenPurpose", t.role_id AS "TokenRoleId",
                   date_trunc('week', c.occurred_at AT TIME ZONE 'UTC')::date AS "Week",
                   count(*)::int AS "Changes",
                   (count(*) FILTER (WHERE c.occurred_at >= {recentSince}))::int AS "Recent",
                   (count(*) FILTER (WHERE c.occurred_at >= c.baseline_from AND c.occurred_at < c.baseline_until))::int
                       AS "Baseline"
              FROM change c
              LEFT JOIN app_user  u ON u.id = c.actor_user_id
              LEFT JOIN api_token t ON t.id = c.actor_token_id
             GROUP BY c.project_id, c.actor_user_id, c.actor_token_id, u.kind, t.purpose, t.role_id, 7
            """).ToListAsync(cancellationToken);
    }
}
