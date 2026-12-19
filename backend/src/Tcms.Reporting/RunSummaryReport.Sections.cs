using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Reporting;

/// <summary>The report's four sections, in the Java's words. An empty one is a sentence, never a blank table.</summary>
internal sealed partial class RunSummaryReport
{
    private static ReportModel.Section ResultsSection(Totals totals, IReadOnlyList<StatusRow> statuses)
    {
        var narrative = totals.Executions == 0
            ? "Nothing has been recorded against this run yet."
            : $"Shares are of the {ReportFigures.Count(totals.Executions)} execution{ReportFigures.Plural(totals.Executions)}"
                + " recorded in this run. Cases in the run that nobody has recorded a "
                + "result for do not appear here at all — the run's scope is not part of "
                + "the execution facts this report is computed from.";

        if (statuses.Count == 0)
        {
            return ReportModel.Section.Text("Results", narrative);
        }

        return new ReportModel.Section(
            "Results",
            narrative,
            new ReportModel.Table(
                ["Status", "Executions", "Share"],
                [.. statuses.Select(status => (IReadOnlyList<string>)
                [
                    status.Kind,
                    ReportFigures.Count(status.Executions),
                    ReportFigures.Share(status.Executions, totals.Executions),
                ])]),
            [new("Executions by status", [.. statuses.Select(status => new ReportModel.Point(status.Kind, status.Executions))])]);
    }

    /// <summary>
    /// A result nobody typed has no executor and a removed account resolves to no name. Each gets a row that says so: dropping
    /// them would make this table stop adding up to the headline.
    /// </summary>
    private async Task<ReportModel.Section> TesterSectionAsync(
        Guid companyId, Guid projectId, Guid runId, Totals totals, CancellationToken cancellationToken)
    {
        const string Heading = "Progress by tester";
        var testers = await TestersAsync(projectId, runId, cancellationToken);
        if (testers.Count == 0)
        {
            return ReportModel.Section.Text(Heading, "No results have been recorded by anybody yet.");
        }

        Guid[] ids = [.. testers.Select(tester => tester.UserId).OfType<Guid>().Distinct()];
        var names = await people.ResolveAsync(companyId, ids, cancellationToken);

        return ReportModel.Section.Of(
            Heading,
            "Every recorded execution is attributed to exactly one row, so these executions "
                + $"sum to the {ReportFigures.Count(totals.Executions)} in the headline.",
            new ReportModel.Table(
                ["Tester", "Executions", "Passed", "Pass rate"],
                [.. testers.Select(tester => (IReadOnlyList<string>)
                [
                    TesterLabel(tester.UserId, names),
                    ReportFigures.Count(tester.Executions),
                    ReportFigures.Count(tester.Passed),
                    ReportFigures.Share(tester.Passed, tester.Executions),
                ])]));
    }

    private static string TesterLabel(Guid? userId, IReadOnlyDictionary<Guid, UserRef> names) =>
        userId switch
        {
            null => "Unattributed",
            { } id => names.TryGetValue(id, out var person) ? person.DisplayName : "Former member",
        };

    /// <summary>
    /// Grouped by the suite each case was filed in when the result was recorded. A result filed nowhere is a row of its own,
    /// for the headline's sake.
    /// </summary>
    private async Task<ReportModel.Section> SuiteSectionAsync(Guid projectId, Guid runId, CancellationToken cancellationToken)
    {
        const string Heading = "Results by suite";
        var suites = await SuitesAsync(projectId, runId, cancellationToken);
        if (suites.Count == 0)
        {
            return ReportModel.Section.Text(Heading, "No results have been recorded against any suite yet.");
        }

        return ReportModel.Section.Of(
            Heading,
            "Paths are as they were when each result was recorded, not as the tree stands now.",
            new ReportModel.Table(
                ["Suite", "Executions", "Passed", "Failed"],
                [.. suites.Select(suite => (IReadOnlyList<string>)
                [
                    suite.Path ?? AggregateExecutionReport.NotFiled,
                    ReportFigures.Count(suite.Executions),
                    ReportFigures.Count(suite.Passed),
                    ReportFigures.Count(suite.Failed),
                ])]));
    }

    /// <summary>
    /// What the second pass rate left out, and why. The table is every live quarantine of the project and the header counts
    /// those that contributed to this run.
    /// </summary>
    private static ReportModel.Section QuarantineSection(Totals totals, IReadOnlyList<QuarantinedCase> quarantined)
    {
        const string Heading = "Quarantined cases";
        if (quarantined.Count == 0)
        {
            return ReportModel.Section.Text(
                Heading,
                "No case in this project is quarantined, so the two pass rates above are the "
                    + "same number and every recorded result counted towards both.");
        }

        var narrative = "These cases are excluded from the "
            + "\"Pass rate (excluding quarantined cases)\" figure above and from nothing else — "
            + "every other number in this report, including the headline pass rate and the "
            + "per-tester and per-suite tables, counts their results in full. Quarantine is "
            + "read as it stands now rather than as it stood when each result was recorded. "
            + $"This table lists every case quarantined in the project — all {ReportFigures.Count(quarantined.Count)}"
            + $" of them — while {ReportFigures.Count(totals.QuarantinedCases)}"
            + $" of those contributed {ReportFigures.Count(totals.QuarantinedExecutions)} of this "
            + $"run's {ReportFigures.Count(totals.Executions)} recorded execution{ReportFigures.Plural(totals.Executions)}.";

        return ReportModel.Section.Of(
            Heading,
            narrative,
            new ReportModel.Table(
                ["Case", "Reason", "Quarantined at"],
                [.. quarantined.Select(entry => (IReadOnlyList<string>)
                    [entry.Label.Display, entry.Reason, UtcInstantJsonConverter.Format(entry.QuarantinedAt)])]));
    }
}
