using System.Globalization;
using Tcms.Reporting;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Reads a <see cref="ReportModel"/> the way a person reads the page: a header value by its label, a section by its heading.</summary>
public static class ReportModelReader
{
    public static string Value(this ReportModel model, string label) =>
        model.Metadata.FirstOrDefault(entry => entry.Label == label)?.Value
        ?? throw new AssertionException($"No metadata entry '{label}'");

    public static int ContributingExecutions(this ReportModel model) =>
        int.Parse(model.Value("Contributing executions"), CultureInfo.InvariantCulture);

    public static ReportModel.Section SectionOf(this ReportModel model, string heading) =>
        model.Sections.FirstOrDefault(section => section.Heading == heading)
        ?? throw new AssertionException($"No section '{heading}'");

    /// <summary>The section's table; null for a section that is narrative only.</summary>
    public static ReportModel.Table? TableOf(this ReportModel model, string heading) => model.SectionOf(heading).Table;

    public static string NarrativeOf(this ReportModel model, string heading) => model.SectionOf(heading).Narrative ?? string.Empty;

    /// <summary>The section's rows; none for a section that is narrative only.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> RowsOf(this ReportModel model, string heading) =>
        model.TableOf(heading)?.Rows ?? [];

    /// <summary>First cell → the whole row.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> RowsByLabel(this ReportModel model, string heading) =>
        model.RowsOf(heading).ToDictionary(row => row[0]);

    /// <summary>First cell → the whole number in <paramref name="column"/>.</summary>
    public static IReadOnlyDictionary<string, int> CountsByLabel(this ReportModel model, string heading, int column = 1) =>
        model.RowsOf(heading).ToDictionary(row => row[0], row => int.Parse(row[column], CultureInfo.InvariantCulture));

    /// <summary>"first cell · second cell" → the whole row, for a table whose rows are named by two columns.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> RowsByPair(this ReportModel model, string heading) =>
        model.RowsOf(heading).ToDictionary(row => $"{row[0]} · {row[1]}");

    /// <summary>"case · version" of the version divergence table, in the table's own order.</summary>
    public static IReadOnlyList<string> DivergentVersions(this ReportModel model) =>
        [.. model.RowsOf("Version divergence").Select(row => $"{row[0]} · {row[1]}")];

    /// <summary>
    /// "case · version" → the three counts alone: the <c>Counted in the totals</c> column is the one that follows the policy.
    /// </summary>
    public static IReadOnlyDictionary<string, string[]> DivergenceCounts(this ReportModel model) =>
        model.RowsByPair("Version divergence").ToDictionary(row => row.Key, row => row.Value.Skip(2).Take(3).ToArray());

    /// <summary>Case label → the versions whose results reached the totals, in the table's own order.</summary>
    public static IReadOnlyDictionary<string, string[]> CountedVersions(this ReportModel model) =>
        model.RowsOf("Version divergence")
            .Where(row => row[5] == "Counted")
            .GroupBy(row => row[0], row => row[1])
            .ToDictionary(versions => versions.Key, versions => versions.ToArray());
}
