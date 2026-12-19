namespace Tcms.Reporting;

/// <summary>
/// What a report is before anything renders it — the Java <c>ReportModel</c>: a title, the header's label/value pairs and
/// the sections, in the order the computation put them. Every cell is text already formatted.
/// </summary>
public sealed record ReportModel(
    string Title, IReadOnlyList<ReportModel.Entry> Metadata, IReadOnlyList<ReportModel.Section> Sections)
{
    public sealed record Entry(string Label, string Value);

    /// <summary>A heading with an optional sentence about the numbers, an optional table and any chart series.</summary>
    public sealed record Section(string Heading, string? Narrative, Table? Table, IReadOnlyList<Series> Series);

    public sealed record Table(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows);

    public sealed record Series(string Name, IReadOnlyList<Point> Points);

    public sealed record Point(string Label, long Value);
}
