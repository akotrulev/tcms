using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;

namespace Tcms.Execution;

/// <summary>
/// The Java <c>CaseFacts</c>: every read this module makes of <c>repository</c>'s tables, in one place (plan 028 D8). The SQL is
/// the Java's, each with its <c>file:line</c>; the only changes are the column aliases EF maps by and <c>IN (:ids)</c> written
/// <c>= ANY(@ids)</c>. No company predicate, as in the Java: row-level security is the company.
/// </summary>
/// <remarks>
/// <see cref="MemberOfSuite"/> and <see cref="ScopeMatch"/> are written once: the count, the ids, the rows, the section counts and
/// the run gate answer one question, and two copies of the predicate would put two numbers for it on two screens.
/// </remarks>
internal sealed class CaseFacts(TcmsDbContext db) : ICaseFacts
{
    // backend/src/main/java/com/tcms/execution/CaseFacts.java:172 — the suite union: filed, added, tagged.
    private const string MemberOfSuite = """
        ( c.suite_id = s.id
          OR EXISTS (SELECT 1 FROM suite_case m
                      WHERE m.suite_id = s.id AND m.case_id = c.id)
          OR EXISTS (SELECT 1 FROM suite_tag_rule r
                       JOIN case_tag t ON t.tag = r.tag AND t.case_id = c.id
                      WHERE r.suite_id = s.id) )
        """;

    private const string MemberOfRoot = """
        ( c.suite_id = root.id
          OR EXISTS (SELECT 1 FROM suite_case m
                      WHERE m.suite_id = root.id AND m.case_id = c.id)
          OR EXISTS (SELECT 1 FROM suite_tag_rule r
                       JOIN case_tag t ON t.tag = r.tag AND t.case_id = c.id
                      WHERE r.suite_id = root.id) )
        """;

    // backend/src/main/java/com/tcms/execution/CaseFacts.java:207 — a plan scope item's three arms. A row with no target (an
    // empty section) matches nothing: each arm is guarded by its own IS NOT NULL.
    private const string ScopeMatch = $"""
        ( (i.case_id IS NOT NULL AND c.id = i.case_id)
          OR (i.suite_id IS NOT NULL AND {MemberOfSuite})
          OR (i.tag IS NOT NULL AND EXISTS (SELECT 1 FROM case_tag pt
                                             WHERE pt.case_id = c.id
                                               AND pt.tag = i.tag)) )
        """;

    private const string PlanScopeJoin = """
        FROM plan_scope_item i
        LEFT JOIN suite s ON s.id = i.suite_id AND s.deleted_at IS NULL
        JOIN test_case c
          ON c.project_id = @projectId
         AND c.deleted_at IS NULL
         AND
        """;

    public async Task<IReadOnlyDictionary<Guid, PinnedCase>> PinnedCasesAsync(
        IReadOnlyCollection<Guid> caseVersionIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseVersionIds);
        if (caseVersionIds.Count == 0)
        {
            return new Dictionary<Guid, PinnedCase>();
        }

        // backend/src/main/java/com/tcms/execution/CaseFacts.java:297
        var rows = await QueryAsync<SnapshotRow>(
            """
            SELECT v.id AS "Id", v.version_no AS "VersionNo", CAST(v.snapshot AS text) AS "Snapshot"
            FROM test_case_version v
            WHERE v.id = ANY(@ids)
            """,
            cancellationToken,
            Ids("ids", caseVersionIds));
        return rows.ToDictionary(row => row.Id, row => PinnedSnapshot.Read(row.VersionNo, row.Snapshot));
    }

    public async Task<IReadOnlyDictionary<Guid, long>> CaseCountsByPlanAsync(
        Guid projectId, IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(planIds);
        if (planIds.Count == 0)
        {
            return new Dictionary<Guid, long>();
        }

        // backend/src/main/java/com/tcms/execution/CaseFacts.java:337
        var rows = await QueryAsync<PlanCountRow>(
            $"""
            SELECT i.plan_id AS "PlanId", COUNT(DISTINCT c.id) AS "Cases"
            {PlanScopeJoin} {ScopeMatch}
            WHERE i.plan_id = ANY(@planIds)
            GROUP BY i.plan_id
            """,
            cancellationToken,
            Id("projectId", projectId),
            Ids("planIds", planIds));
        return rows.ToDictionary(row => row.PlanId, row => row.Cases);
    }

    public async Task<IReadOnlyList<Guid>> CaseIdsInPlanScopeAsync(Guid projectId, Guid planId, CancellationToken cancellationToken)
    {
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:373
        var rows = await QueryAsync<CaseSequenceRow>(
            $"""
            SELECT DISTINCT c.id AS "CaseId", c.key_seq AS "KeySeq"
            {PlanScopeJoin} {ScopeMatch}
            WHERE i.plan_id = @planId
            ORDER BY c.key_seq
            """,
            cancellationToken,
            Id("projectId", projectId),
            Id("planId", planId));
        return [.. rows.Select(row => row.CaseId)];
    }

    public async Task<IReadOnlyList<Guid>> CaseIdsInRunScopeAsync(
        Guid projectId,
        IReadOnlyCollection<Guid> caseIds,
        IReadOnlyCollection<Guid> suiteIds,
        IReadOnlyCollection<string> tags,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        ArgumentNullException.ThrowIfNull(suiteIds);
        ArgumentNullException.ThrowIfNull(tags);
        if (RunScopeSql(caseIds.Count > 0, suiteIds.Count > 0, tags.Count > 0) is not { } sql)
        {
            return [];
        }

        var parameters = new List<NpgsqlParameter> { Id("projectId", projectId) };
        if (caseIds.Count > 0)
        {
            parameters.Add(Ids("caseIds", caseIds));
        }

        if (suiteIds.Count > 0)
        {
            parameters.Add(Ids("suiteIds", suiteIds));
        }

        if (tags.Count > 0)
        {
            parameters.Add(Texts("tags", tags));
        }

        var rows = await QueryAsync<CaseSequenceRow>(sql, cancellationToken, [.. parameters]);
        return [.. rows.Select(row => row.CaseId)];
    }

    /// <summary>
    /// The run scope's one scan with only the arms that have members, or null when none has — so an arm nobody named costs
    /// nothing. backend/src/main/java/com/tcms/execution/CaseFacts.java:451
    /// </summary>
    internal static string? RunScopeSql(bool cases, bool suites, bool tags)
    {
        var arms = new List<string>(3);
        if (cases)
        {
            arms.Add("c.id = ANY(@caseIds)");
        }

        if (suites)
        {
            arms.Add($"""
                EXISTS (SELECT 1 FROM suite s
                         WHERE s.id = ANY(@suiteIds)
                           AND s.project_id = c.project_id
                           AND s.deleted_at IS NULL
                           AND {MemberOfSuite})
                """);
        }

        if (tags)
        {
            arms.Add("EXISTS (SELECT 1 FROM case_tag rt WHERE rt.case_id = c.id AND rt.tag = ANY(@tags))");
        }

        return arms.Count == 0
            ? null
            : $"""
            SELECT DISTINCT c.id AS "CaseId", c.key_seq AS "KeySeq"
            FROM test_case c
            WHERE c.project_id = @projectId
              AND c.deleted_at IS NULL
              AND ({string.Join(" OR ", arms)})
            ORDER BY c.key_seq
            """;
    }

    public async Task<IReadOnlyList<ScopedCase>> CasesInPlanScopeAsync(Guid projectId, Guid planId, CancellationToken cancellationToken)
    {
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:523
        var rows = await QueryAsync<ScopedCase>(
            $"""
            SELECT DISTINCT c.id AS "Id", c.key AS "Key", c.key_seq AS "KeySeq", c.title AS "Title",
                            c.suite_id AS "SuiteId", cs.key AS "SuiteKey", cs.name AS "SuiteName"
            {PlanScopeJoin} {ScopeMatch}
            LEFT JOIN suite cs ON cs.id = c.suite_id
            WHERE i.plan_id = @planId
            ORDER BY c.key_seq
            """,
            cancellationToken,
            Id("projectId", projectId),
            Id("planId", planId));
        return rows;
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>> CaseIdsByPlansAsync(
        Guid projectId, IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(planIds);
        if (planIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlySet<Guid>>();
        }

        // backend/src/main/java/com/tcms/execution/CaseFacts.java:576
        var rows = await QueryAsync<PlanCaseRow>(
            $"""
            SELECT DISTINCT i.plan_id AS "PlanId", c.id AS "CaseId"
            {PlanScopeJoin} {ScopeMatch}
            WHERE i.plan_id = ANY(@planIds)
            """,
            cancellationToken,
            Id("projectId", projectId),
            Ids("planIds", planIds));
        return rows.GroupBy(row => row.PlanId)
            .ToDictionary(group => group.Key, IReadOnlySet<Guid> (group) => group.Select(row => row.CaseId).ToHashSet());
    }

    public async Task<IReadOnlyList<PlansBlockedFromRunning>> PlansBlockedByUnapprovedCasesAsync(
        Guid projectId, CancellationToken cancellationToken)
    {
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:625
        var rows = await QueryAsync<PlanNameRow>(
            $"""
            SELECT p.id AS "PlanId", p.key AS "Key", p.name AS "Name"
            FROM test_plan p
            WHERE p.project_id = @projectId
              AND p.deleted_at IS NULL
              AND p.archived_at IS NULL
              AND EXISTS (
                  SELECT 1
                    {PlanScopeJoin} {ScopeMatch}
                   WHERE i.plan_id = p.id
                     AND c.lifecycle_status <> 'APPROVED')
            ORDER BY p.key_seq
            """,
            cancellationToken,
            Id("projectId", projectId));
        return [.. rows.Select(row => new PlansBlockedFromRunning(row.Key, row.Name, row.PlanId))];
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, long>>> CaseCountsBySectionAsync(
        Guid projectId, IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(planIds);
        if (planIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyDictionary<string, long>>();
        }

        // backend/src/main/java/com/tcms/execution/CaseFacts.java:678
        var rows = await QueryAsync<SectionCountRow>(
            $"""
            SELECT i.plan_id AS "PlanId", i.section_name AS "Section", COUNT(DISTINCT c.id) AS "Cases"
            {PlanScopeJoin} {ScopeMatch}
            WHERE i.plan_id = ANY(@planIds)
              AND i.section_name IS NOT NULL
            GROUP BY i.plan_id, i.section_name
            """,
            cancellationToken,
            Id("projectId", projectId),
            Ids("planIds", planIds));
        return rows.GroupBy(row => row.PlanId).ToDictionary(
            group => group.Key,
            IReadOnlyDictionary<string, long> (group) => group.ToDictionary(row => row.Section, row => row.Cases, StringComparer.Ordinal));
    }

    public Task<IReadOnlySet<Guid>> LiveSuiteIdsAsync(Guid projectId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:927, `suite`
        LiveIdsAsync(
            """SELECT t.id AS "Value" FROM suite t WHERE t.project_id = @projectId AND t.deleted_at IS NULL AND t.id = ANY(@ids)""",
            projectId,
            ids,
            cancellationToken);

    public Task<IReadOnlySet<Guid>> LiveCaseIdsAsync(Guid projectId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:927, `test_case`
        LiveIdsAsync(
            """SELECT t.id AS "Value" FROM test_case t WHERE t.project_id = @projectId AND t.deleted_at IS NULL AND t.id = ANY(@ids)""",
            projectId,
            ids,
            cancellationToken);

    public async Task<IReadOnlyList<string>> UnapprovedCasesAsync(
        Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        if (caseIds.Count == 0)
        {
            return [];
        }

        // backend/src/main/java/com/tcms/execution/CaseFacts.java:752
        return await QueryAsync<string>(
            """
            SELECT c.key AS "Value"
            FROM test_case c
            WHERE c.project_id = @projectId
              AND c.deleted_at IS NULL
              AND c.id = ANY(@caseIds)
              AND c.lifecycle_status <> 'APPROVED'
            ORDER BY c.key_seq
            """,
            cancellationToken,
            Id("projectId", projectId),
            Ids("caseIds", caseIds));
    }

    public Task<IReadOnlyDictionary<string, Guid>> CaseIdsByAutomationKeyAsync(
        Guid projectId, IReadOnlyCollection<string> keys, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:862, `c.automation_key`
        KeyedLookupAsync(
            """
            SELECT c.automation_key AS "Key", c.id AS "CaseId" FROM test_case c
            WHERE c.project_id = @projectId AND c.deleted_at IS NULL AND c.automation_key = ANY(@keys)
            """,
            projectId,
            keys,
            cancellationToken);

    public Task<IReadOnlyDictionary<string, Guid>> CaseIdsByDisplayKeyAsync(
        Guid projectId, IReadOnlyCollection<string> keys, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:862, `c.key`
        KeyedLookupAsync(
            """
            SELECT c.key AS "Key", c.id AS "CaseId" FROM test_case c
            WHERE c.project_id = @projectId AND c.deleted_at IS NULL AND c.key = ANY(@keys)
            """,
            projectId,
            keys,
            cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> CaseKeysAsync(
        Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        if (caseIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        // backend/src/main/java/com/tcms/execution/CaseFacts.java:831
        var rows = await QueryAsync<KeyedRow>(
            """
            SELECT c.id AS "CaseId", c.key AS "Key"
            FROM test_case c
            WHERE c.project_id = @projectId AND c.id = ANY(@caseIds)
            """,
            cancellationToken,
            Id("projectId", projectId),
            Ids("caseIds", caseIds));
        return rows.ToDictionary(row => row.CaseId, row => row.Key);
    }

    public async Task<IReadOnlySet<Guid>> QuarantinedCaseIdsAsync(IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        if (caseIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        // backend/src/main/java/com/tcms/execution/CaseFacts.java:911
        var rows = await QueryAsync<Guid>(
            """
            SELECT f.case_id AS "Value"
              FROM case_flake f
             WHERE f.quarantined
               AND f.case_id = ANY(@caseIds)
            """,
            cancellationToken,
            Ids("caseIds", caseIds));
        return rows.ToHashSet();
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> CurrentVersionIdsAsync(
        Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        if (caseIds.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        // backend/src/main/java/com/tcms/execution/CaseFacts.java:957
        var rows = await QueryAsync<PinRow>(
            """
            SELECT c.id AS "CaseId", v.id AS "VersionId"
            FROM test_case c
            JOIN test_case_version v
              ON v.case_id = c.id AND v.version_no = c.current_version_no
            WHERE c.project_id = @projectId
              AND c.deleted_at IS NULL
              AND c.id = ANY(@caseIds)
            """,
            cancellationToken,
            Id("projectId", projectId),
            Ids("caseIds", caseIds));
        return rows.ToDictionary(row => row.CaseId, row => row.VersionId);
    }

    public async Task<int?> CurrentVersionNoAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:996
        var rows = await QueryAsync<int?>(
            """
            SELECT c.current_version_no AS "Value"
            FROM test_case c
            WHERE c.project_id = @projectId
              AND c.deleted_at IS NULL
              AND c.id = @caseId
            """,
            cancellationToken,
            Id("projectId", projectId),
            Id("caseId", caseId));
        return rows.Count == 0 ? null : rows[0];
    }

    public Task<IReadOnlyList<VersionMark>> VersionMarkersAsync(Guid caseId, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:1039
        MarkersAsync(
            """
            SELECT v.version_no AS "VersionNo", v.created_at AS "CreatedAt", v.created_by AS "CreatedBy",
                   v.change_comment AS "ChangeComment"
            FROM test_case_version v
            WHERE v.case_id = @id
            ORDER BY v.version_no
            """,
            caseId,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> CaseIdsInSuiteAsync(Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:1098 — deleted cases are IN, deleted suites are not.
        await QueryAsync<Guid>(
            $"""
            SELECT DISTINCT c.id AS "Value"
            FROM suite root
            JOIN test_case c
              ON c.project_id = root.project_id
             AND {MemberOfRoot}
            WHERE root.project_id = @projectId
              AND root.deleted_at IS NULL
              AND root.id = @suiteId
            """,
            cancellationToken,
            Id("projectId", projectId),
            Id("suiteId", suiteId));

    public Task<IReadOnlyList<VersionMark>> SuiteVersionMarkersAsync(Guid suiteId, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/execution/CaseFacts.java:1134
        MarkersAsync(
            """
            SELECT v.version_no AS "VersionNo", v.created_at AS "CreatedAt", v.created_by AS "CreatedBy",
                   v.change_comment AS "ChangeComment"
            FROM suite_version v
            WHERE v.suite_id = @id
            ORDER BY v.version_no
            """,
            suiteId,
            cancellationToken);

    private async Task<IReadOnlySet<Guid>> LiveIdsAsync(
        string sql, Guid projectId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return ids.Count == 0
            ? new HashSet<Guid>()
            : (await QueryAsync<Guid>(sql, cancellationToken, Id("projectId", projectId), Ids("ids", ids))).ToHashSet();
    }

    private async Task<IReadOnlyDictionary<string, Guid>> KeyedLookupAsync(
        string sql, Guid projectId, IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0)
        {
            return new Dictionary<string, Guid>(StringComparer.Ordinal);
        }

        var rows = await QueryAsync<KeyedRow>(sql, cancellationToken, Id("projectId", projectId), Texts("keys", keys));
        // `automation_key` is unique per company and `key` per project; the Java's map.put keeps the last of a pair, and so does this.
        var byKey = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            byKey[row.Key] = row.CaseId;
        }

        return byKey;
    }

    private async Task<IReadOnlyList<VersionMark>> MarkersAsync(string sql, Guid id, CancellationToken cancellationToken)
    {
        var rows = await QueryAsync<MarkRow>(sql, cancellationToken, Id("id", id));
        return [.. rows.Select(row => new VersionMark(
            row.VersionNo,
            new DateTimeOffset(DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc)),
            row.CreatedBy,
            row.ChangeComment))];
    }

    private async Task<IReadOnlyList<TRow>> QueryAsync<TRow>(string sql, CancellationToken cancellationToken, params NpgsqlParameter[] parameters) =>
        await db.Database.SqlQueryRaw<TRow>(sql, [.. parameters]).ToListAsync(cancellationToken);

    private static NpgsqlParameter<Guid> Id(string name, Guid value) => new(name, value);

    private static NpgsqlParameter<Guid[]> Ids(string name, IReadOnlyCollection<Guid> values) => new(name, [.. values]);

    private static NpgsqlParameter<string[]> Texts(string name, IReadOnlyCollection<string> values) => new(name, [.. values]);

    private sealed record SnapshotRow(Guid Id, int VersionNo, string Snapshot);

    private sealed record PlanCountRow(Guid PlanId, long Cases);

    private sealed record CaseSequenceRow(Guid CaseId, long KeySeq);

    private sealed record PlanCaseRow(Guid PlanId, Guid CaseId);

    private sealed record PlanNameRow(Guid PlanId, string Key, string Name);

    private sealed record SectionCountRow(Guid PlanId, string Section, long Cases);

    private sealed record KeyedRow(Guid CaseId, string Key);

    private sealed record PinRow(Guid CaseId, Guid VersionId);

    private sealed record MarkRow(int VersionNo, DateTime CreatedAt, Guid? CreatedBy, string? ChangeComment);
}
