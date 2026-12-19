using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http.Contract;

namespace Tcms.Reporting;

/// <summary>
/// The eight statements, the Java SQL as it is (plan 031 D7); the changes are the quoted column aliases EF maps by and
/// <c>IN (:ids)</c> written <c>= ANY(@ids)</c>. Two row sets: <c>selected</c> is every execution the selection covers, and
/// <c>resolved</c> is what the policy keeps of it. Inconsistencies, retries and divergence live in what the policy discards, so
/// they read <c>selected</c>.
/// </summary>
internal sealed partial class AggregateExecutionReport
{
    private static string SelectedCte(AggregateSelection selection) =>
        """
        WITH selected AS (
            SELECT f.execution_id, f.case_id, f.case_version_id, f.configuration_id,
                   f.status_kind, f.counts_as_pass, f.executed_at, f.suite_path,
                   f.feature_ids, f.automation_status, f.source
              FROM execution_fact f
             WHERE f.project_id = @projectId

        """ + selection.Where() + "\n)";

    /// <summary>
    /// The policy as one window over <c>selected</c>, ordered as <c>execution</c>'s resolution orders: a result nobody timed is
    /// the oldest, and under <c>WORST</c> a recorded verdict beats no verdict before severity is read.
    /// </summary>
    private static string ResolvedCte(AggregateSelection selection)
    {
        var selected = SelectedCte(selection);
        if (selection.Policy == AggregationPolicy.ALL)
        {
            return selected + ", resolved AS (SELECT * FROM selected)";
        }

        var partition = selection.Policy == AggregationPolicy.LATEST_PER_CONFIG
            ? "s.case_id, s.configuration_id"
            : "s.case_id";
        var order = selection.Policy == AggregationPolicy.WORST
            ? "(s.status_kind NOT IN ('UNTESTED', 'RETEST', 'WIP')) DESC, " + SeverityRank() + " ASC, s.execution_id DESC"
            : "s.executed_at DESC NULLS LAST, s.execution_id DESC";

        return $"""
            {selected}
            , ranked AS (
                SELECT s.*, row_number() OVER (
                           PARTITION BY {partition} ORDER BY {order}) AS rn
                  FROM selected s
            )
            , resolved AS (SELECT * FROM ranked WHERE rn = 1)

            """;
    }

    /// <summary>A kind the ladder does not know ranks worst: a defect must never make a report look better than the truth.</summary>
    private static string SeverityRank() =>
        "CASE s.status_kind"
        + string.Concat(Ladder.Select((kind, rank) => FormattableString.Invariant($" WHEN '{kind}' THEN {rank}")))
        + " ELSE -1 END";

    private async Task<List<TRow>> QueryAsync<TRow>(
        string sql,
        Guid projectId,
        AggregateSelection selection,
        CancellationToken cancellationToken,
        params NpgsqlParameter[] extra)
    {
        object[] parameters = [new NpgsqlParameter<Guid>("projectId", projectId), .. selection.Parameters(), .. extra];
        return await db.Database.SqlQueryRaw<TRow>(sql, parameters).ToListAsync(cancellationToken);
    }

    private async Task<Totals> TotalsAsync(
        Guid projectId, AggregateSelection selection, Guid[] quarantined, CancellationToken cancellationToken)
    {
        const string IsQuarantined = "r.case_id = ANY(@quarantinedCaseIds)";

        // AggregateExecutionReport.java:916
        var rows = await QueryAsync<Totals>(
            ResolvedCte(selection) + $"""
            SELECT count(*)                                 AS "Executions",
                   count(DISTINCT r.case_id)                AS "Cases",
                   count(*) FILTER (WHERE r.counts_as_pass) AS "Passed",
                   count(*) FILTER (WHERE {IsQuarantined})             AS "QuarantinedExecutions",
                   count(DISTINCT r.case_id) FILTER (
                       WHERE {IsQuarantined})                          AS "QuarantinedCases",
                   count(*) FILTER (
                       WHERE {IsQuarantined} AND r.counts_as_pass)     AS "QuarantinedPassed"
              FROM resolved r
            """,
            projectId,
            selection,
            cancellationToken,
            new NpgsqlParameter<Guid[]>("quarantinedCaseIds", quarantined));
        return rows[0];
    }

    /// <summary>
    /// In the status kinds' own order, never by count, so two reports compare row by row. A kind this build does not know is
    /// carried at the end: dropping it would stop the table adding up to the totals.
    /// </summary>
    private async Task<IReadOnlyList<StatusRow>> StatusesAsync(
        Guid projectId, AggregateSelection selection, CancellationToken cancellationToken)
    {
        // AggregateExecutionReport.java:951
        var rows = await QueryAsync<StatusRow>(
            ResolvedCte(selection) + """
            SELECT r.status_kind AS "Kind", count(*) AS "Executions", count(DISTINCT r.case_id) AS "Cases"
              FROM resolved r
             GROUP BY r.status_kind
            """,
            projectId,
            selection,
            cancellationToken);

        return [.. rows.OrderBy(row => Enum.TryParse<StatusKind>(row.Kind, out var kind) ? (int)kind : int.MaxValue)];
    }

    private Task<List<GroupRow>> SuiteGroupsAsync(
        Guid projectId, AggregateSelection selection, CancellationToken cancellationToken) =>
        // AggregateExecutionReport.java:982
        QueryAsync<GroupRow>(
            ResolvedCte(selection) + """
            SELECT COALESCE(r.suite_path::text, '')                  AS "Label",
                   count(*)                                          AS "Executions",
                   count(*) FILTER (WHERE r.status_kind = 'FAILED')  AS "Failed"
              FROM resolved r
             GROUP BY COALESCE(r.suite_path::text, '')
             ORDER BY count(*) FILTER (WHERE r.status_kind = 'FAILED') DESC, 1
            """,
            projectId,
            selection,
            cancellationToken);

    /// <summary>The <c>LEFT</c> join is what keeps a result with no feature: a cross join would drop it.</summary>
    private Task<List<FeatureGroupRow>> FeatureGroupsAsync(
        Guid projectId, AggregateSelection selection, CancellationToken cancellationToken) =>
        // AggregateExecutionReport.java:1030
        QueryAsync<FeatureGroupRow>(
            ResolvedCte(selection) + """
            SELECT fid                                                AS "FeatureId",
                   count(*)                                          AS "Executions",
                   count(*) FILTER (WHERE r.status_kind = 'FAILED')  AS "Failed"
              FROM resolved r
              LEFT JOIN LATERAL unnest(
                       CASE WHEN r.feature_ids IS NULL OR cardinality(r.feature_ids) = 0
                            THEN ARRAY[NULL]::uuid[]
                            ELSE r.feature_ids END) AS fid ON true
             GROUP BY fid
             ORDER BY count(*) FILTER (WHERE r.status_kind = 'FAILED') DESC, 1
            """,
            projectId,
            selection,
            cancellationToken);

    private Task<List<InconsistentCaseRow>> InconsistentCasesAsync(
        Guid projectId, AggregateSelection selection, CancellationToken cancellationToken) =>
        // AggregateExecutionReport.java:1083
        QueryAsync<InconsistentCaseRow>(
            SelectedCte(selection) + """
            , cells AS (
                SELECT s.case_id, s.configuration_id, s.case_version_id,
                       count(*) FILTER (WHERE s.counts_as_pass)         AS passed,
                       count(*) FILTER (WHERE s.status_kind = 'FAILED') AS failed
                  FROM selected s
                 GROUP BY s.case_id, s.configuration_id, s.case_version_id
            )
            , per_case AS (
                SELECT s.case_id,
                       count(*)                                        AS executions,
                       count(*) FILTER (WHERE s.counts_as_pass)         AS passed,
                       count(*) FILTER (WHERE s.status_kind = 'FAILED') AS failed,
                       count(DISTINCT s.configuration_id)              AS configurations,
                       count(DISTINCT s.case_version_id)               AS versions
                  FROM selected s
                 GROUP BY s.case_id
            )
            SELECT p.case_id AS "CaseId", p.executions AS "Executions", p.passed AS "Passed", p.failed AS "Failed",
                   p.configurations AS "Configurations", p.versions AS "Versions",
                   bool_or(c.passed > 0 AND c.failed > 0) AS "WithinOneCell"
              FROM per_case p
              JOIN cells c ON c.case_id = p.case_id
             WHERE p.passed > 0 AND p.failed > 0
             GROUP BY p.case_id, p.executions, p.passed, p.failed, p.configurations, p.versions
             ORDER BY "WithinOneCell" DESC, p.failed DESC, p.executions DESC, p.case_id
            """,
            projectId,
            selection,
            cancellationToken);

    /// <summary>
    /// One row per (case, version) of every case run at more than one. The <c>EXISTS</c> asks the resolved set whether the
    /// version reached the totals. Most versions first, then most failures; versions ascend inside a case, and one that no
    /// longer resolves sorts last, being the absence of a number and not v0.
    /// </summary>
    private async Task<IReadOnlyList<VersionRow>> VersionDivergenceAsync(
        Guid projectId, AggregateSelection selection, CancellationToken cancellationToken)
    {
        // AggregateExecutionReport.java:1144
        var rows = await QueryAsync<StoredVersionRow>(
            ResolvedCte(selection) + """
            , diverged AS (
                SELECT s.case_id
                  FROM selected s
                 GROUP BY s.case_id
                HAVING count(DISTINCT s.case_version_id) > 1
            )
            , per_version AS (
                SELECT s.case_id, s.case_version_id,
                       count(*)                                         AS executions,
                       count(*) FILTER (WHERE s.counts_as_pass)         AS passed,
                       count(*) FILTER (WHERE s.status_kind = 'FAILED') AS failed
                  FROM selected s
                  JOIN diverged d ON d.case_id = s.case_id
                 GROUP BY s.case_id, s.case_version_id
            )
            SELECT v.case_id AS "CaseId", v.case_version_id AS "VersionId", v.executions AS "Executions",
                   v.passed AS "Passed", v.failed AS "Failed",
                   EXISTS (SELECT 1 FROM resolved r
                            WHERE r.case_id = v.case_id
                              AND r.case_version_id = v.case_version_id) AS "Counted"
              FROM per_version v
            """,
            projectId,
            selection,
            cancellationToken);
        if (rows.Count == 0)
        {
            return [];
        }

        var labels = await source.CaseLabelsAsync(projectId, [.. rows.Select(row => row.CaseId).Distinct()], cancellationToken);
        var numbers = await source.CaseVersionNumbersAsync(projectId, [.. rows.Select(row => row.VersionId)], cancellationToken);
        var perCase = rows.GroupBy(row => row.CaseId)
            .ToDictionary(versions => versions.Key, versions => (Versions: versions.Count(), Failed: versions.Sum(row => row.Failed)));

        return
        [
            .. rows
                .Select(row => new VersionRow(
                    row.CaseId,
                    LabelOf(labels, row.CaseId),
                    row.VersionId,
                    numbers.TryGetValue(row.VersionId, out var number) ? number : null,
                    row.Executions,
                    row.Passed,
                    row.Failed,
                    row.Counted))
                .OrderByDescending(row => perCase[row.CaseId].Versions)
                .ThenByDescending(row => perCase[row.CaseId].Failed)
                .ThenBy(row => row.CaseLabel, StringComparer.Ordinal)
                .ThenBy(row => row.CaseId.ToString(), StringComparer.Ordinal)
                .ThenBy(row => row.VersionNo ?? int.MaxValue)
                .ThenBy(row => row.VersionId.ToString(), StringComparer.Ordinal),
        ];
    }

    private Task<List<SplitRow>> AutomationSplitAsync(
        Guid projectId, AggregateSelection selection, CancellationToken cancellationToken) =>
        // AggregateExecutionReport.java:1222
        QueryAsync<SplitRow>(
            ResolvedCte(selection) + """
            SELECT r.automation_status AS "AutomationStatus", r.source AS "Source",
                   count(*)                                 AS "Executions",
                   count(*) FILTER (WHERE r.counts_as_pass) AS "Passed"
              FROM resolved r
             GROUP BY r.automation_status, r.source
             ORDER BY r.automation_status, r.source
            """,
            projectId,
            selection,
            cancellationToken);

    private async Task<RetryRow> RetryOutcomesAsync(
        Guid projectId, AggregateSelection selection, CancellationToken cancellationToken)
    {
        // AggregateExecutionReport.java:1253
        var rows = await QueryAsync<RetryRow>(
            SelectedCte(selection) + """
            , attempts AS (
                SELECT s.case_id, s.configuration_id, s.case_version_id, s.counts_as_pass,
                       row_number() OVER (
                           PARTITION BY s.case_id, s.configuration_id, s.case_version_id
                           ORDER BY s.executed_at ASC NULLS LAST, s.execution_id ASC) AS attempt
                  FROM selected s
            )
            , groups AS (
                SELECT bool_or(a.counts_as_pass AND a.attempt = 1) AS first_passed,
                       bool_or(a.counts_as_pass)                   AS ever_passed
                  FROM attempts a
                 GROUP BY a.case_id, a.configuration_id, a.case_version_id
            )
            SELECT count(*) FILTER (WHERE g.first_passed)                       AS "FirstAttempt",
                   count(*) FILTER (WHERE NOT g.first_passed AND g.ever_passed) AS "AfterRetry",
                   count(*) FILTER (WHERE NOT g.ever_passed)                    AS "NeverPassed"
              FROM groups g
            """,
            projectId,
            selection,
            cancellationToken);
        return rows[0];
    }

    private sealed record Totals(
        long Executions, long Cases, long Passed, long QuarantinedExecutions, long QuarantinedCases, long QuarantinedPassed)
    {
        public long TrustedExecutions => Executions - QuarantinedExecutions;

        public long TrustedPassed => Passed - QuarantinedPassed;
    }

    private sealed record StatusRow(string Kind, long Executions, long Cases);

    private sealed record GroupRow(string Label, long Executions, long Failed);

    private sealed record FeatureGroupRow(Guid? FeatureId, long Executions, long Failed);

    private sealed record InconsistentCaseRow(
        Guid CaseId, long Executions, long Passed, long Failed, long Configurations, long Versions, bool WithinOneCell);

    private sealed record StoredVersionRow(Guid CaseId, Guid VersionId, long Executions, long Passed, long Failed, bool Counted);

    private sealed record VersionRow(
        Guid CaseId,
        string CaseLabel,
        Guid VersionId,
        int? VersionNo,
        long Executions,
        long Passed,
        long Failed,
        bool Counted);

    private sealed record SplitRow(string AutomationStatus, string Source, long Executions, long Passed);

    private sealed record RetryRow(long FirstAttempt, long AfterRetry, long NeverPassed);
}
