using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting;

/// <summary>
/// The Java <c>RunSummaryReport</c>: one run's status breakdown, progress per tester, duration and results by suite, read from
/// <c>execution_fact</c> (the queries part).
/// </summary>
/// <remarks>
/// The fact log holds recorded executions only, so every rate is passed over recorded and never over the run's scope, and the
/// model says so. One run holds at most one result per case, so no aggregation policy applies. Quarantined cases are left out
/// of a second pass rate only, printed beside the first.
/// </remarks>
internal sealed partial class RunSummaryReport(
    TcmsDbContext db,
    ExecutionSource source,
    IPeopleDirectory people,
    ICompanyContext company,
    TimeProvider time) : IRunSummaryReport
{
    public const string TypeName = "run_summary";

    public string Type => TypeName;

    public string Description => "A single run: status breakdown, progress per tester, and results by suite.";

    public Task<ReportModel> ComputeAsync(Guid projectId, ReportParameters parameters, CancellationToken cancellationToken) =>
        ComputeTrace.RunAsync(
            TypeName,
            company.CompanyId,
            projectId,
            time,
            () => ModelOfAsync(projectId, parameters, cancellationToken),
            cancellationToken);

    /// <summary>
    /// A run nobody recorded anything for and a run that does not exist both yield no facts, so the run is looked up first and
    /// an unknown one is refused. The quarantines are read once: the totals filter by them and the last section names them.
    /// </summary>
    private async Task<ReportModel> ModelOfAsync(Guid projectId, ReportParameters parameters, CancellationToken cancellationToken)
    {
        var companyId = company.CompanyId ?? throw new CompanyContextMissingException();
        var runId = parameters.RequireUuid("runId");
        var run = await source.FindRunAsync(projectId, runId, cancellationToken)
            ?? throw ReportRefusal.Because("This project has no run with that id");

        var quarantined = await source.QuarantinedCasesAsync(projectId, cancellationToken);
        var totals = await TotalsAsync(projectId, runId, [.. quarantined.Select(entry => entry.CaseId)], cancellationToken);
        var statuses = await StatusesAsync(projectId, runId, cancellationToken);

        ReportModel.Section[] sections =
        [
            ResultsSection(totals, statuses),
            await TesterSectionAsync(companyId, projectId, runId, totals, cancellationToken),
            await SuiteSectionAsync(projectId, runId, cancellationToken),
            QuarantineSection(totals, quarantined),
        ];

        var label = await db.ProjectLabelAsync(projectId, cancellationToken);
        return new ReportModel($"Run summary — {run.Key}", Metadata(label ?? "—", run, totals), sections);
    }

    private static IReadOnlyList<ReportModel.Entry> Metadata(string project, RunHeader run, Totals totals) =>
    [
        new("Project", project),
        new("Run", $"{run.Key} — {run.Name}"),
        new("Recorded executions", ReportFigures.Count(totals.Executions)),
        new("Distinct cases", ReportFigures.Count(totals.Cases)),
        new("Passed", ReportFigures.Count(totals.Passed)),
        new("Pass rate (of recorded)", ReportFigures.Share(totals.Passed, totals.Executions)),
        new("Pass rate (excluding quarantined cases)", ReportFigures.Share(totals.TrustedPassed, totals.TrustedExecutions)),
        new(
            "Quarantined cases in this run",
            $"{ReportFigures.Count(totals.QuarantinedCases)} ({ReportFigures.Count(totals.QuarantinedExecutions)} "
            + $"execution{ReportFigures.Plural(totals.QuarantinedExecutions)}, not counted in the rate above)"),
        new("Total recorded duration", ReportFigures.Duration(totals.TotalMs)),
        new("Aggregation policy", "Not applicable — one run holds at most one result per case"),
    ];
}
