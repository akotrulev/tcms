using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>SpecLinkage</c> (<c>queries.tsv</c> <c>SpecLinkage.java:176</c>): <c>unlinked</c> and <c>outdated_spec_changed</c>, derived from the
/// <c>case_doc_link</c> mirror <see cref="DocumentationFacts"/> rewrote earlier in the same unit of work.
/// </summary>
/// <remarks>
/// An <c>EXTERNAL_ISSUE</c> link is an annotation and not a traceability edge, so it must not take a case out of <c>unlinked</c>: the count is over every
/// mirror row but those, and without the clause it silently counts them. Do not tidy it away (the Java class header argues it, and a test asserts the signal).
/// </remarks>
internal sealed class SpecLinkage(TcmsDbContext db) : ISpecLinkage
{
    public Task<int> RecomputeLinkageSignalsAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO case_health (
                    case_id, company_id, project_id,
                    outdated_spec_changed, unlinked, computed_at)
            SELECT c.id, c.company_id, c.project_id,
                   coalesce(links.spec_moved, false),
                   links.total = 0,
                   {now}
              FROM test_case c
              LEFT JOIN LATERAL (
                       SELECT count(*)         AS total,
                              bool_or(l.stale) AS spec_moved
                         FROM case_doc_link l
                        WHERE l.case_id = c.id
                          AND l.target_kind <> 'EXTERNAL_ISSUE'
                   ) links ON true
             WHERE c.deleted_at IS NULL
                ON CONFLICT (case_id) DO UPDATE
               SET outdated_spec_changed = EXCLUDED.outdated_spec_changed,
                   unlinked              = EXCLUDED.unlinked,
                   computed_at           = EXCLUDED.computed_at
            """,
            cancellationToken);
}
