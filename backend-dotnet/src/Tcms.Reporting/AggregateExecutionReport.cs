using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Reporting;

/// <summary>
/// The Java <c>AggregateExecutionReport</c>: executions across a selection of plans, suites, features and dates, under a stated
/// aggregation policy. The policy is resolved in SQL over <c>execution_fact</c> (the queries part), a second implementation of
/// what the plan page answers; a test compares the two with each other.
/// </summary>
/// <remarks>
/// It reads the fact log, so it is the one <see cref="DataFreshness.Projected"/> report, and its denominator is recorded
/// executions: an execution with no result has no fact row. Quarantined cases are left out of a second pass rate only, printed
/// beside the first, never in place of it.
/// </remarks>
internal sealed partial class AggregateExecutionReport(
    TcmsDbContext db,
    ExecutionSource source,
    ICompanyContext company,
    TimeProvider time) : IAggregateExecutionReport
{
    public const string TypeName = "aggregate_execution";

    /// <summary>What a result filed under no suite prints as.</summary>
    public const string NotFiled = "(not filed)";

    private const string Unclassified = "(no feature)";

    private const string WithinOneCell = "Within one configuration and version";

    private static readonly StatusKind[] Ladder =
    [
        StatusKind.FAILED,
        StatusKind.BLOCKED,
        StatusKind.RETEST,
        StatusKind.WIP,
        StatusKind.UNTESTED,
        StatusKind.SKIPPED,
        StatusKind.PASSED,
    ];

    public string Type => TypeName;

    public string Description =>
        "Executions across a selection of plans, suites, features and dates, resolved under a stated aggregation policy.";

    public DataFreshness Freshness => DataFreshness.Projected;

    public IReadOnlyList<StatusKind> WorstFirst => Ladder;

    public Task<ReportModel> ComputeAsync(Guid projectId, ReportParameters parameters, CancellationToken cancellationToken) =>
        ComputeTrace.RunAsync(
            TypeName,
            company.CompanyId,
            projectId,
            time,
            () => ModelOfAsync(projectId, AggregateSelection.Parse(parameters), cancellationToken),
            cancellationToken);

    /// <summary>The quarantines are read once: the totals filter by them, the header counts them and the last section names them.</summary>
    private async Task<ReportModel> ModelOfAsync(Guid projectId, AggregateSelection selection, CancellationToken cancellationToken)
    {
        var quarantined = await source.QuarantinedCasesAsync(projectId, cancellationToken);
        var totals = await TotalsAsync(projectId, selection, [.. quarantined.Select(entry => entry.CaseId)], cancellationToken);
        var statuses = await StatusesAsync(projectId, selection, cancellationToken);
        var divergence = await VersionDivergenceAsync(projectId, selection, cancellationToken);

        ReportModel.Section[] sections =
        [
            ResultsSection(selection, totals, statuses),
            await InconsistencySectionAsync(projectId, selection, totals, cancellationToken),
            DivergenceSection(totals, divergence),
            await SuiteSectionAsync(projectId, selection, cancellationToken),
            await FeatureSectionAsync(projectId, selection, cancellationToken),
            await AutomationSectionAsync(projectId, selection, totals, cancellationToken),
            await RetrySectionAsync(projectId, selection, totals, cancellationToken),
            QuarantineSection(totals, quarantined),
        ];

        return new ReportModel(
            "Aggregate execution report",
            await MetadataAsync(projectId, selection, totals, divergence, cancellationToken),
            sections);
    }

    /// <summary>The divergence count is printed at zero too: a line that appears only when there is something to say reads like one never computed.</summary>
    private async Task<IReadOnlyList<ReportModel.Entry>> MetadataAsync(
        Guid projectId,
        AggregateSelection selection,
        Totals totals,
        IReadOnlyList<VersionRow> divergence,
        CancellationToken cancellationToken)
    {
        var label = await db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => project.Id == projectId)
            .Select(project => project.Key + " — " + project.Name)
            .SingleOrDefaultAsync(cancellationToken);

        return
        [
            new("Project", label ?? "—"),
            .. selection.Applied(),
            new("Contributing executions", ReportFigures.Count(totals.Executions)),
            new("Distinct cases", ReportFigures.Count(totals.Cases)),
            new("Passed", ReportFigures.Count(totals.Passed)),
            new("Pass rate (of contributing executions)", ReportFigures.Share(totals.Passed, totals.Executions)),
            new("Pass rate (excluding quarantined cases)", ReportFigures.Share(totals.TrustedPassed, totals.TrustedExecutions)),
            new(
                "Quarantined cases in this selection",
                $"{ReportFigures.Count(totals.QuarantinedCases)} ({ReportFigures.Count(totals.QuarantinedExecutions)} "
                + $"execution{Plural(totals.QuarantinedExecutions)}, not counted in the rate above)"),
            new(
                "Cases executed at more than one version",
                ReportFigures.Count(divergence.Select(row => row.CaseId).Distinct().Count())),
        ];
    }

    private static string Plural(long count) => count == 1 ? "" : "s";
}
