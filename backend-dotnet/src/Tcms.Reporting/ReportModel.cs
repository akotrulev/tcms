namespace Tcms.Reporting;

/// <summary>
/// What a report is before anything renders it — the Java <c>ReportModel</c>: a title, the header's label/value pairs and
/// the sections, in the order the computation put them. Every cell is text already formatted, and every list is copied.
/// </summary>
public sealed record ReportModel(
    string Title, IReadOnlyList<ReportModel.Entry> Metadata, IReadOnlyList<ReportModel.Section> Sections)
{
    public IReadOnlyList<Entry> Metadata { get; } = [.. Metadata];

    public IReadOnlyList<Section> Sections { get; } = [.. Sections];

    public sealed record Entry(string Label, string Value);

    /// <summary>A heading with an optional sentence about the numbers, an optional table and any chart series.</summary>
    public sealed record Section(string Heading, string? Narrative, Table? Table, IReadOnlyList<Series> Series)
    {
        public IReadOnlyList<Series> Series { get; } = [.. Series];

        /// <summary>A section that is a table and no chart.</summary>
        public static Section Of(string heading, string? narrative, Table table) => new(heading, narrative, table, []);

        /// <summary>A section with nothing to tabulate, which says so and does not render blank.</summary>
        public static Section Text(string heading, string narrative) => new(heading, narrative, null, []);
    }

    /// <summary>Column headings and rows. A row of any other width is refused: it would put a number under the wrong heading.</summary>
    public sealed record Table(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows)
    {
        public IReadOnlyList<string> Columns { get; } = [.. Columns];

        public IReadOnlyList<IReadOnlyList<string>> Rows { get; } = Rows.All(row => row.Count == Columns.Count)
            ? [.. Rows.Select(row => (IReadOnlyList<string>)[.. row])]
            : throw new ArgumentException($"A report row must have one cell per column: {Columns.Count} columns", nameof(Rows));
    }

    public sealed record Series(string Name, IReadOnlyList<Point> Points)
    {
        public IReadOnlyList<Point> Points { get; } = [.. Points];
    }

    public sealed record Point(string Label, long Value);
}
