using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting;

/// <summary>
/// The Java <c>ExecutionSource</c>: the one place reporting names the tables <c>execution</c>, <c>repository</c> and
/// <c>project</c> own (plan 031 D7). The reads are here, the fact-log and rollup statements in the other two parts; all run on the
/// scope's connection and transaction.
/// </summary>
internal sealed partial class ExecutionSource(TcmsDbContext db) : IExecutionSource
{
    /// <summary>The key and name of one run of the project, deleted ones included, or null when the project has no such run.</summary>
    public async Task<RunHeader?> FindRunAsync(Guid projectId, Guid runId, CancellationToken cancellationToken)
    {
        // ExecutionSource.java:339
        var rows = await db.Database.SqlQuery<RunHeader>($"""
            SELECT r.key AS "Key", r.name AS "Name"
              FROM test_run r
             WHERE r.id = {runId}
               AND r.project_id = {projectId}
            """).ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : rows[0];
    }

    public async Task<IReadOnlyDictionary<Guid, CaseLabel>> CaseLabelsAsync(
        Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        if (caseIds.Count == 0)
        {
            return new Dictionary<Guid, CaseLabel>();
        }

        Guid[] ids = [.. caseIds];

        // ExecutionSource.java:394
        var rows = await db.Database.SqlQuery<CaseLabelRow>($"""
            SELECT c.id AS "Id", c.key AS "Key", c.title AS "Title"
              FROM test_case c
             WHERE c.project_id = {projectId}
               AND c.id = ANY({ids})
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id, row => new CaseLabel(row.Key, row.Title));
    }

    public async Task<IReadOnlyDictionary<Guid, int>> CaseVersionNumbersAsync(
        Guid projectId, IReadOnlyCollection<Guid> versionIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(versionIds);
        if (versionIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        Guid[] ids = [.. versionIds];

        // ExecutionSource.java:557
        var rows = await db.Database.SqlQuery<CaseVersionRow>($"""
            SELECT v.id AS "Id", v.version_no AS "VersionNo"
              FROM test_case_version v
              JOIN test_case c ON c.id = v.case_id
             WHERE c.project_id = {projectId}
               AND v.id = ANY({ids})
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id, row => row.VersionNo);
    }

    public async Task<IReadOnlyList<QuarantinedCase>> QuarantinedCasesAsync(Guid projectId, CancellationToken cancellationToken)
    {
        // ExecutionSource.java:475
        var rows = await db.Database.SqlQuery<QuarantinedCaseRow>($"""
            SELECT c.id AS "Id", c.key AS "Key", c.title AS "Title",
                   f.quarantine_reason AS "Reason", f.quarantined_at AS "QuarantinedAt"
              FROM case_flake f
              JOIN test_case c ON c.id = f.case_id
             WHERE f.project_id = {projectId}
               AND f.quarantined
             ORDER BY c.key_seq
            """).ToListAsync(cancellationToken);
        return [.. rows.Select(row => new QuarantinedCase(row.Id, new CaseLabel(row.Key, row.Title), row.Reason, row.QuarantinedAt))];
    }

    private sealed record CaseLabelRow(Guid Id, string Key, string Title);

    private sealed record CaseVersionRow(Guid Id, int VersionNo);

    private sealed record QuarantinedCaseRow(Guid Id, string Key, string Title, string Reason, DateTimeOffset QuarantinedAt);
}
