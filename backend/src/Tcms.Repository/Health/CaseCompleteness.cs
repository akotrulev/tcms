using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>CaseCompleteness</c> (<c>queries.tsv</c> <c>CaseCompleteness.java:162</c>): <c>incomplete</c>, an approved case with no steps, no expected
/// result anywhere (the case's own outcome, a step's, or a <c>THEN</c> step) or no classification. Only an approved case can be incomplete: a draft is
/// allowed to be unfinished. It reads the module's own tables, but as one set-based upsert it stays SQL with the rest (plan 027 D5).
/// </summary>
internal sealed class CaseCompleteness(TcmsDbContext db) : ICaseCompleteness
{
    public Task<int> RecomputeIncompleteAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO case_health (
                    case_id, company_id, project_id,
                    incomplete, computed_at)
            SELECT c.id, c.company_id, c.project_id,
                   c.lifecycle_status = 'APPROVED'
                       AND (NOT EXISTS (SELECT 1 FROM test_step s
                                         WHERE s.case_id = c.id)
                            OR (coalesce(btrim(c.expected_outcome), '') = ''
                                AND NOT EXISTS (SELECT 1 FROM test_step s
                                                 WHERE s.case_id = c.id
                                                   AND coalesce(btrim(s.expected_result), '') <> '')
                                AND NOT EXISTS (SELECT 1 FROM test_step s
                                                 WHERE s.case_id = c.id
                                                   AND s.keyword = 'THEN'))
                            OR NOT EXISTS (SELECT 1 FROM case_classification cc
                                            WHERE cc.case_id = c.id)),
                   {now}
              FROM test_case c
             WHERE c.deleted_at IS NULL
                ON CONFLICT (case_id) DO UPDATE
               SET incomplete  = EXCLUDED.incomplete,
                   computed_at = EXCLUDED.computed_at
            """,
            cancellationToken);
}
