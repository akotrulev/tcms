using System.Text;

namespace Tcms.Reporting;

/// <summary>
/// GitHub-Flavored Markdown — the Java <c>MarkdownReportRenderer</c>, the format pasted into a pull request or a tracker
/// comment. A series becomes a table of labels and values.
/// </summary>
/// <remarks>
/// Every cell is user-controlled text, and one pipe in a name would shift each number after it under the wrong heading
/// while the document still read as a report.
/// </remarks>
internal sealed class MarkdownReportRenderer : IReportRenderer
{
    public ReportFormat Format => ReportFormat.MD;

    public string ContentType => "text/markdown; charset=utf-8";

    public string FileExtension => "md";

    public byte[] Render(ReportDocument document)
    {
        var model = document.Report;
        var output = new StringBuilder().Append("# ").Append(Inline(model.Title)).Append("\n\n");

        foreach (var entry in document.HeaderBlock())
        {
            output.Append("- **").Append(Inline(entry.Label)).Append(":** ").Append(Inline(entry.Value)).Append('\n');
        }

        output.Append('\n');

        foreach (var section in model.Sections)
        {
            output.Append("## ").Append(Inline(section.Heading)).Append("\n\n");
            if (section.Narrative is { } narrative)
            {
                output.Append(Inline(narrative)).Append("\n\n");
            }

            if (section.Table is { } table)
            {
                Table(output, table);
            }

            foreach (var series in section.Series)
            {
                output.Append("### ").Append(Inline(series.Name)).Append("\n\n")
                    .Append("| Label | Value |\n| --- | ---: |\n");
                foreach (var point in series.Points)
                {
                    output.Append("| ").Append(Cell(point.Label)).Append(" | ")
                        .Append(ReportFigures.Count(point.Value)).Append(" |\n");
                }

                output.Append('\n');
            }
        }

        return Encoding.UTF8.GetBytes(output.ToString());
    }

    private static void Table(StringBuilder output, ReportModel.Table table)
    {
        output.Append('|');
        foreach (var column in table.Columns)
        {
            output.Append(' ').Append(Cell(column)).Append(" |");
        }

        output.Append("\n|").AppendJoin("", Enumerable.Repeat(" --- |", table.Columns.Count)).Append('\n');
        foreach (var row in table.Rows)
        {
            output.Append('|');
            foreach (var value in row)
            {
                output.Append(' ').Append(Cell(value)).Append(" |");
            }

            output.Append('\n');
        }

        output.Append('\n');
    }

    // A blank cell would close against its own delimiter in some readers.
    private static string Cell(string value) =>
        string.IsNullOrWhiteSpace(value) ? "—" : Inline(value).Replace("|", "\\|");

    private static string Inline(string value) => value.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
}
