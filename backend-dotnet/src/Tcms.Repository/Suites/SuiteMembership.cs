using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Suites;

/// <summary>
/// <strong>What a suite holds</strong> — the one implementation of the union, and the reason there must be exactly one.
/// A suite's members are three arms, unioned and deduped: the cases <em>filed</em> in it (<c>test_case.suite_id</c>), the
/// cases <em>added</em> to it (<c>suite_case</c>) and every live case carrying <em>any</em> of its tags (<c>suite_tag_rule</c>
/// joined to <c>case_tag</c>). The tree's counts, the case grid's suite filter and a run's scope all mean this.
/// </summary>
/// <remarks>
/// Raw SQL, the Java text kept (plan 027 D5), because EF cannot say the <c>FILTER</c> clauses or the three-way
/// <c>EXISTS</c> join as one statement. Each carries the explicit <c>company_id</c> predicate beside <c>FORCE ROW LEVEL
/// SECURITY</c>, as the Java did, so a future mismatch returns nothing rather than something. Deleted cases are excluded from
/// every arm and deleted suites from every read.
/// </remarks>
internal sealed class SuiteMembership(TcmsDbContext db)
{
    /// <summary>
    /// How many live cases each of a project's suites holds, by the whole union — a suite with no members is absent, not zero.
    /// backend/src/main/java/com/tcms/repository/SuiteMembership.java:83
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, long>> CountsBySuiteAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await db.Database.SqlQuery<SuiteCountRow>($"""
            SELECT s.id AS "SuiteId", COUNT(DISTINCT c.id) AS "Members"
              FROM suite s
              JOIN test_case c
                ON c.company_id = s.company_id
               AND c.project_id = s.project_id
               AND c.deleted_at IS NULL
               AND ( c.suite_id = s.id
                  OR EXISTS (SELECT 1 FROM suite_case m
                              WHERE m.suite_id = s.id AND m.case_id = c.id)
                  OR EXISTS (SELECT 1 FROM suite_tag_rule r
                               JOIN case_tag t ON t.tag = r.tag AND t.case_id = c.id
                              WHERE r.suite_id = s.id) )
             WHERE s.company_id = {companyId}
               AND s.project_id = {projectId}
               AND s.deleted_at IS NULL
             GROUP BY s.id
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.SuiteId, row => row.Members);
    }

    /// <summary>
    /// The same union split into the filed and tagged arms, over the <em>same</em> join so an arm cannot select a case the
    /// union does not. They do not sum to <see cref="CountsBySuiteAsync"/>: a case filed here and tagged here is in both.
    /// The added arm is the length of <c>caseIds</c>, which the response already carries.
    /// backend/src/main/java/com/tcms/repository/SuiteMembership.java:140
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, Arms>> ArmsBySuiteAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken)
    {
        var rows = await db.Database.SqlQuery<SuiteArmsRow>($"""
            SELECT s.id AS "SuiteId",
                   COUNT(DISTINCT c.id) FILTER (WHERE c.suite_id = s.id) AS "Filed",
                   COUNT(DISTINCT c.id) FILTER (
                       WHERE EXISTS (SELECT 1 FROM suite_tag_rule r
                                       JOIN case_tag t
                                         ON t.tag = r.tag AND t.case_id = c.id
                                      WHERE r.suite_id = s.id)) AS "Tagged"
              FROM suite s
              JOIN test_case c
                ON c.company_id = s.company_id
               AND c.project_id = s.project_id
               AND c.deleted_at IS NULL
               AND ( c.suite_id = s.id
                  OR EXISTS (SELECT 1 FROM suite_case m
                              WHERE m.suite_id = s.id AND m.case_id = c.id)
                  OR EXISTS (SELECT 1 FROM suite_tag_rule r
                               JOIN case_tag t ON t.tag = r.tag AND t.case_id = c.id
                              WHERE r.suite_id = s.id) )
             WHERE s.company_id = {companyId}
               AND s.project_id = {projectId}
               AND s.deleted_at IS NULL
             GROUP BY s.id
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.SuiteId, row => new Arms(row.Filed, row.Tagged));
    }

    /// <summary>
    /// Every live case in one suite, by the whole union — the set a run scoped on that suite covers. Ordered by
    /// <c>key_seq</c>, not id: <c>TC-10000</c> sorts before <c>TC-9999</c> as text.
    /// backend/src/main/java/com/tcms/repository/SuiteMembership.java:204
    /// </summary>
    public async Task<IReadOnlyList<Guid>> CaseIdsInAsync(Guid companyId, Guid projectId, Guid suiteId, CancellationToken cancellationToken)
    {
        var rows = await db.Database.SqlQuery<CaseSequenceRow>($"""
            SELECT DISTINCT c.id AS "CaseId", c.key_seq AS "KeySeq"
              FROM suite s
              JOIN test_case c
                ON c.company_id = s.company_id
               AND c.project_id = s.project_id
               AND c.deleted_at IS NULL
               AND ( c.suite_id = s.id
                  OR EXISTS (SELECT 1 FROM suite_case m
                              WHERE m.suite_id = s.id AND m.case_id = c.id)
                  OR EXISTS (SELECT 1 FROM suite_tag_rule r
                               JOIN case_tag t ON t.tag = r.tag AND t.case_id = c.id
                              WHERE r.suite_id = s.id) )
             WHERE s.company_id = {companyId}
               AND s.project_id = {projectId}
               AND s.deleted_at IS NULL
               AND s.id = {suiteId}
             ORDER BY c.key_seq
            """).ToListAsync(cancellationToken);
        return [.. rows.Select(row => row.CaseId)];
    }

    /// <summary>
    /// Which of a project's suites each case belongs to — the inverse, reading the same three arms in the same order. Cases
    /// that no suite holds are absent.
    /// backend/src/main/java/com/tcms/repository/SuiteMembership.java:251
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<Guid>>> SuitesByCaseAsync(
        Guid companyId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        if (caseIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<Guid>>();
        }

        var ids = caseIds.ToArray();
        var rows = await db.Database.SqlQuery<CaseSuiteRow>($"""
            SELECT c.id AS "CaseId", s.id AS "SuiteId"
              FROM test_case c
              JOIN suite s
                ON s.company_id = c.company_id
               AND s.project_id = c.project_id
               AND s.deleted_at IS NULL
               AND ( c.suite_id = s.id
                  OR EXISTS (SELECT 1 FROM suite_case m
                              WHERE m.suite_id = s.id AND m.case_id = c.id)
                  OR EXISTS (SELECT 1 FROM suite_tag_rule r
                               JOIN case_tag t ON t.tag = r.tag AND t.case_id = c.id
                              WHERE r.suite_id = s.id) )
             WHERE c.company_id = {companyId}
               AND c.id = ANY({ids})
             ORDER BY s.key_seq
            """).ToListAsync(cancellationToken);
        return rows
            .GroupBy(row => row.CaseId)
            .ToDictionary(group => group.Key, IReadOnlyList<Guid> (group) => [.. group.Select(row => row.SuiteId)]);
    }

    /// <summary>Two of a suite's three arms — the two only SQL can answer.</summary>
    /// <param name="Filed">Cases whose <c>suite_id</c> is this suite.</param>
    /// <param name="Tagged">Live cases matching any of the suite's tag rules, however many match.</param>
    public sealed record Arms(long Filed, long Tagged)
    {
        /// <summary>The normal answer for a suite nobody has filed, added or tagged anything into.</summary>
        public static readonly Arms None = new(0, 0);
    }

    internal sealed record SuiteCountRow(Guid SuiteId, long Members);

    internal sealed record SuiteArmsRow(Guid SuiteId, long Filed, long Tagged);

    internal sealed record CaseSequenceRow(Guid CaseId, long KeySeq);

    internal sealed record CaseSuiteRow(Guid CaseId, Guid SuiteId);
}
