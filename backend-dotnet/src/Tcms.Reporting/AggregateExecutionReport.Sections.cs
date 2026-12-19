using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Project.Persistence;

namespace Tcms.Reporting;

/// <summary>
/// The report's eight sections, in the Java's words. An empty one is a sentence, never a blank table: saying nothing is a
/// finding and must not read as a failure to compute.
/// </summary>
internal sealed partial class AggregateExecutionReport
{
    private const string NothingContributes = "No results contribute to this selection.";

    private static ReportModel.Section ResultsSection(
        AggregateSelection selection, Totals totals, IReadOnlyList<StatusRow> statuses)
    {
        if (totals.Executions == 0)
        {
            return ReportModel.Section.Text("Results", selection.IsWholeProject
                ? "No executions have been recorded in this project yet."
                : "No recorded execution matches this selection. The project may still hold "
                    + "results outside the plans, suites, features or dates selected here.");
        }

        var narrative = $"Shares are of the {ReportFigures.Count(totals.Executions)} execution{Plural(totals.Executions)}"
            + $" that contribute under {selection.Policy}. Cases with no recorded result do not appear here at all — "
            + "a selection's scope is not part of the execution facts this report is computed from.";

        return new ReportModel.Section(
            "Results",
            narrative,
            new ReportModel.Table(
                ["Status", "Executions", "Distinct cases", "Share"],
                [.. statuses.Select(status => (IReadOnlyList<string>)
                [
                    status.Kind,
                    ReportFigures.Count(status.Executions),
                    ReportFigures.Count(status.Cases),
                    ReportFigures.Share(status.Executions, totals.Executions),
                ])]),
            [new("Executions by status", [.. statuses.Select(status => new ReportModel.Point(status.Kind, status.Executions))])]);
    }

    /// <summary>
    /// Cases that both passed and failed, over every contributing execution and never the resolved ones: the policy's job is to
    /// collapse exactly this, so computed after it the section would be empty for every project. A blocked result is no
    /// failure. The last column says whether the disagreement is inside one (configuration, version) — a flake — or across.
    /// </summary>
    private async Task<ReportModel.Section> InconsistencySectionAsync(
        Guid projectId, AggregateSelection selection, Totals totals, CancellationToken cancellationToken)
    {
        const string Heading = "Inconsistent results";
        var cases = await InconsistentCasesAsync(projectId, selection, cancellationToken);
        if (cases.Count == 0)
        {
            return ReportModel.Section.Text(Heading, totals.Executions == 0
                ? NothingContributes
                : "No case in this selection both passed and failed. Every recorded result for "
                    + "a case agrees with that case's other results, so there is no instability here to chase.");
        }

        var labels = await source.CaseLabelsAsync(projectId, [.. cases.Select(row => row.CaseId)], cancellationToken);

        return ReportModel.Section.Of(
            Heading,
            "Cases with at least one pass and at least one failure. This section reads every "
                + "contributing execution and deliberately ignores the aggregation policy — "
                + "the policy's job is to collapse exactly the disagreement listed here, so "
                + "under it every case has one result and none of them can differ. A case "
                + "that was blocked and later passed is not listed: nothing failed. "
                + "Instability within one configuration and version first.",
            new ReportModel.Table(
                ["Case", "Executions", "Passed", "Failed", "Disagreement"],
                [.. cases.Select(row => (IReadOnlyList<string>)
                [
                    LabelOf(labels, row.CaseId),
                    ReportFigures.Count(row.Executions),
                    ReportFigures.Count(row.Passed),
                    ReportFigures.Count(row.Failed),
                    DisagreementOf(row),
                ])]));
    }

    private static string DisagreementOf(InconsistentCaseRow row) =>
        row switch
        {
            { WithinOneCell: true } => WithinOneCell,
            { Configurations: > 1, Versions: > 1 } => "Across configurations and versions",
            { Configurations: > 1 } => "Across configurations",
            _ => "Across versions",
        };

    /// <summary>
    /// Cases run at more than one version of their own text, whatever the outcomes, and whether each version reached the totals.
    /// The closing sentence is chosen by the rows themselves, not by the policy's name.
    /// </summary>
    private static ReportModel.Section DivergenceSection(Totals totals, IReadOnlyList<VersionRow> divergence)
    {
        const string Heading = "Version divergence";
        if (divergence.Count == 0)
        {
            return ReportModel.Section.Text(Heading, totals.Executions == 0
                ? NothingContributes
                : "Every case in this selection was executed at one version of its own text, so "
                    + "no figure in this report averages results for two different tests.");
        }

        var blends = divergence.Where(row => row.Counted).GroupBy(row => row.CaseId).Any(versions => versions.Skip(1).Any());

        return ReportModel.Section.Of(
            Heading,
            "Cases the selection executed at more than one version of their own text. Results "
                + "recorded against two versions are results for two different tests, so a "
                + "single figure over both describes neither. Like the inconsistency "
                + "callout, this reads every contributing execution and ignores the "
                + "aggregation policy, which is what makes divergence invisible rather than "
                + "what removes it. A case is listed whether or not its versions disagree — "
                + "two failures at two versions are still two tests. "
                + (blends
                    ? "Under this policy more than one version of the same case reaches "
                        + "the totals above, so those totals average results across versions."
                    : "Under this policy one version of each case reaches the totals "
                        + "above and the rest do not, so the totals average nothing "
                        + "— but the results marked Not counted are in no figure in "
                        + "this report except this table."),
            new ReportModel.Table(
                ["Case", "Version", "Executions", "Passed", "Failed", "Counted in the totals"],
                [.. divergence.Select(row => (IReadOnlyList<string>)
                [
                    row.CaseLabel,
                    row.VersionNo is { } number ? FormattableString.Invariant($"v{number}") : row.VersionId.ToString(),
                    ReportFigures.Count(row.Executions),
                    ReportFigures.Count(row.Passed),
                    ReportFigures.Count(row.Failed),
                    row.Counted ? "Counted" : "Not counted",
                ])]));
    }

    /// <summary>Failures by the suite each case was filed in when the result was recorded.</summary>
    private async Task<ReportModel.Section> SuiteSectionAsync(
        Guid projectId, AggregateSelection selection, CancellationToken cancellationToken)
    {
        const string Heading = "Failures by suite";
        var suites = await SuiteGroupsAsync(projectId, selection, cancellationToken);
        if (suites.Count == 0)
        {
            return ReportModel.Section.Text(Heading, NothingContributes);
        }

        return ReportModel.Section.Of(
            Heading,
            "Paths are as they were when each result was recorded, not as the project is "
                + "organised now. Worst failure rate first.",
            FailureTable("Suite", suites.Select(row => new GroupRow(
                row.Label.Length == 0 ? NotFiled : row.Label, row.Executions, row.Failed))));
    }

    /// <summary>
    /// Failures by feature. A case with two features counts under both, so this is the one table that does not add up to the
    /// headline; a retired feature still names what failed under it, and a deleted one prints its id.
    /// </summary>
    private async Task<ReportModel.Section> FeatureSectionAsync(
        Guid projectId, AggregateSelection selection, CancellationToken cancellationToken)
    {
        const string Heading = "Failures by feature";
        var features = await FeatureGroupsAsync(projectId, selection, cancellationToken);
        if (features.Count == 0)
        {
            return ReportModel.Section.Text(Heading, NothingContributes);
        }

        Guid[] ids = [.. features.Select(row => row.FeatureId).OfType<Guid>()];
        var names = await db.Set<ClassificationValue>().AsNoTracking()
            .Where(value => ids.Contains(value.Id))
            .ToDictionaryAsync(value => value.Id, value => value.Name, cancellationToken);

        return ReportModel.Section.Of(
            Heading,
            "A case classified under several features is counted under each, so these "
                + "executions add up to more than the headline. Worst failure rate first.",
            FailureTable("Feature", features.Select(row => new GroupRow(
                row.FeatureId is { } id ? names.GetValueOrDefault(id, id.ToString()) : Unclassified,
                row.Executions,
                row.Failed))));
    }

    private static ReportModel.Table FailureTable(string dimension, IEnumerable<GroupRow> groups) =>
        new(
            [dimension, "Executions", "Failed", "Failure rate"],
            [.. groups.Select(row => (IReadOnlyList<string>)
            [
                row.Label,
                ReportFigures.Count(row.Executions),
                ReportFigures.Count(row.Failed),
                ReportFigures.Share(row.Failed, row.Executions),
            ])]);

    /// <summary>The case's automation status against how its result arrived: two columns that read alike and disagree.</summary>
    private async Task<ReportModel.Section> AutomationSectionAsync(
        Guid projectId, AggregateSelection selection, Totals totals, CancellationToken cancellationToken)
    {
        const string Heading = "Manual and automated";
        var split = await AutomationSplitAsync(projectId, selection, cancellationToken);
        if (split.Count == 0)
        {
            return ReportModel.Section.Text(Heading, totals.Executions == 0
                ? NothingContributes
                : "No contributing execution carries an automation status or a source.");
        }

        return ReportModel.Section.Of(
            Heading,
            "Two dimensions, because the fact log holds two: the automation status is the "
                + "case's, as it stood when the result was recorded, and the source is how "
                + "that result arrived. They disagree in both directions — an automated case "
                + "executed by hand, or a case still marked manual whose results come from "
                + "CI — and such a row is a signal about the repository, not a category of "
                + "testing. Shares are of each row's own executions.",
            new ReportModel.Table(
                ["Automation status", "Source", "Executions", "Passed", "Pass rate"],
                [.. split.Select(row => (IReadOnlyList<string>)
                [
                    row.AutomationStatus,
                    row.Source,
                    ReportFigures.Count(row.Executions),
                    ReportFigures.Count(row.Passed),
                    ReportFigures.Share(row.Passed, row.Executions),
                ])]));
    }

    /// <summary>
    /// First attempt against after a retry, per (case, configuration, version) and, like the inconsistency callout, ignoring the
    /// policy, which would leave one attempt per group.
    /// </summary>
    private async Task<ReportModel.Section> RetrySectionAsync(
        Guid projectId, AggregateSelection selection, Totals totals, CancellationToken cancellationToken)
    {
        const string Heading = "First attempt and retries";
        var outcomes = await RetryOutcomesAsync(projectId, selection, cancellationToken);
        var groups = outcomes.FirstAttempt + outcomes.AfterRetry + outcomes.NeverPassed;
        if (groups == 0)
        {
            return ReportModel.Section.Text(Heading, totals.Executions == 0
                ? NothingContributes
                : "No contributing execution can be ordered into attempts.");
        }

        ReportModel.Point[] points =
        [
            new("Passed on the first attempt", outcomes.FirstAttempt),
            new("Passed only after a retry", outcomes.AfterRetry),
            new("Never passed", outcomes.NeverPassed),
        ];

        return new ReportModel.Section(
            Heading,
            "Each group is one case, on one configuration, at one version — the only unit under "
                + "which a retry means anything: a failure on one configuration followed by "
                + "a pass on another is not a retry, and neither is a failure before an edit "
                + "followed by a pass after it. One case can therefore appear in several "
                + "groups, so these do not add up to the distinct-case count above. Like the "
                + "inconsistency callout, this section ignores the aggregation policy, which "
                + "would leave one attempt per group and no retries to count.",
            new ReportModel.Table(
                ["Outcome", "Case, configuration and version", "Share"],
                [.. points.Select(point => (IReadOnlyList<string>)
                    [point.Label, ReportFigures.Count(point.Value), ReportFigures.Share(point.Value, groups)])]),
            [new("Retry outcomes", points)]);
    }

    /// <summary>
    /// What the second pass rate left out, and why. The table is every live quarantine of the project and the header counts
    /// those that contributed, so a quarantined case nobody runs still shows.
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
            + "every other number in this report, including the headline pass rate, counts "
            + "their results in full. Quarantine is read as it stands now rather than as it "
            + "stood when each result was recorded, so a test quarantined today is excluded "
            + "from this figure for the whole selection, however old the results are. "
            + $"This table lists every case quarantined in the project — all {ReportFigures.Count(quarantined.Count)}"
            + $" of them — while {ReportFigures.Count(totals.QuarantinedCases)}"
            + $" of those contributed {ReportFigures.Count(totals.QuarantinedExecutions)}"
            + $" of this selection's {ReportFigures.Count(totals.Executions)} execution{Plural(totals.Executions)}"
            + ". A case listed here with nothing in the selection is one nobody is running at all.";

        return ReportModel.Section.Of(
            Heading,
            narrative,
            new ReportModel.Table(
                ["Case", "Reason", "Quarantined at"],
                [.. quarantined.Select(entry => (IReadOnlyList<string>)
                    [Display(entry.Label), entry.Reason, UtcInstantJsonConverter.Format(entry.QuarantinedAt)])]));
    }

    /// <summary>A case that no longer resolves prints its id: dropping the row would take the finding with it.</summary>
    private static string LabelOf(IReadOnlyDictionary<Guid, CaseLabel> labels, Guid caseId) =>
        labels.TryGetValue(caseId, out var label) ? Display(label) : caseId.ToString();

    private static string Display(CaseLabel label) => $"{label.Key} — {label.Title}";
}
