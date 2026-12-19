using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting;

/// <summary>
/// The Java <c>CoverageMatrixReport</c>: one documentation page walked heading by heading, each statement with the cases that
/// claim to verify it and their latest results (<see cref="CoverageMatrix"/>). The page is one page, not its subtree.
/// </summary>
/// <remarks>
/// The policy is <c>LATEST</c> and the model says so: the question is whether a statement is verified now. The denominator is
/// the document's statements, which the fact log cannot supply.
/// </remarks>
internal sealed class CoverageMatrixReport(
    TcmsDbContext db,
    DocumentationSource documents,
    ExecutionSource executions,
    ICompanyContext company,
    TimeProvider time) : ICoverageMatrixReport
{
    public const string TypeName = "coverage_matrix";

    public string Type => TypeName;

    public string Description =>
        "A specification with its verification evidence inline: every documented statement, "
        + "the cases that claim to verify it, and their latest results.";

    public Task<ReportModel> ComputeAsync(Guid projectId, ReportParameters parameters, CancellationToken cancellationToken) =>
        ComputeTrace.RunAsync(
            TypeName,
            company.CompanyId,
            projectId,
            time,
            () => ModelOfAsync(projectId, parameters, cancellationToken),
            cancellationToken);

    private async Task<ReportModel> ModelOfAsync(Guid projectId, ReportParameters parameters, CancellationToken cancellationToken)
    {
        var pageId = parameters.RequireUuid("docPageId");
        var page = await documents.FindPageAsync(projectId, pageId, cancellationToken)
            ?? throw new ArgumentException("This project has no documentation page with that id");

        var blocks = await documents.BlocksAsync(pageId, cancellationToken);
        var verifying = await documents.VerifyingCasesByBlockAsync(pageId, cancellationToken);
        Guid[] caseIds = [.. verifying.Values.SelectMany(cases => cases).Distinct()];
        var labels = await executions.CaseLabelsAsync(projectId, caseIds, cancellationToken);
        var latest = await LatestResultsAsync(projectId, caseIds, cancellationToken);
        var reading = CoverageMatrix.Read(blocks, verifying, labels, latest);
        var project = await db.ProjectLabelAsync(projectId, cancellationToken);

        ReportModel.Entry[] metadata =
        [
            new("Project", project ?? "—"),
            new("Document", $"{page.Key} — {page.Title}"),
            new("Document version", FormattableString.Invariant($"v{page.VersionNo}")),
            new("Document status", page.Status),
            new("Statements", ReportFigures.Count(reading.Statements)),
            new("Covered", ReportFigures.Count(reading.Covered)),
            new("Coverage", ReportFigures.Share(reading.Covered, reading.Statements)),
            new("Aggregation policy", "LATEST — each case's most recent recorded result across every run"),
        ];

        return new ReportModel($"Coverage matrix — {page.Title}", metadata, reading.Sections);
    }

    /// <summary>
    /// Ordered as the aggregate report's <c>LATEST</c> is, clause for clause, a result nobody timed being the oldest: check
    /// both when either moves. A case with no row has never been run.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, LatestResult>> LatestResultsAsync(
        Guid projectId, Guid[] caseIds, CancellationToken cancellationToken)
    {
        if (caseIds.Length == 0)
        {
            return new Dictionary<Guid, LatestResult>();
        }

        // CoverageMatrixReport.java:439
        var rows = await db.Database.SqlQuery<LatestRow>($"""
            SELECT DISTINCT ON (f.case_id)
                   f.case_id AS "CaseId", f.status_kind AS "StatusKind",
                   f.counts_as_pass AS "CountsAsPass", f.executed_at AS "ExecutedAt"
              FROM execution_fact f
             WHERE f.project_id = {projectId}
               AND f.case_id = ANY({caseIds})
             ORDER BY f.case_id, f.executed_at DESC NULLS LAST, f.execution_id DESC
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.CaseId, row => new LatestResult(row.StatusKind, row.CountsAsPass, row.ExecutedAt));
    }

    private sealed record LatestRow(Guid CaseId, string StatusKind, bool CountsAsPass, DateTimeOffset? ExecutedAt);
}
