using System.Globalization;
using System.Text;

namespace Tcms.Reporting;

/// <summary>
/// One self-contained HTML file — the Java <c>HtmlReportRenderer</c>, and the format a client is sent. No script, link,
/// image or absolute URL: it is opened from an attachment, possibly offline. A chart is a labelled <c>div</c> bar with its
/// number beside it, so a mail client that strips the stylesheet loses the picture and keeps the figure.
/// </summary>
/// <remarks>
/// Written by hand so that <see cref="Text"/> is the one way a string reaches the output: every value in a report is
/// user-controlled. <c>HtmlEncoder</c> is not used, because it rewrites non-ASCII text as numeric references.
/// </remarks>
internal sealed class HtmlReportRenderer : IReportRenderer
{
    private static readonly string Style = """
        :root { color-scheme: light; }
        body { font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Arial,
               sans-serif; color: #1a1a1a; background: #fff; margin: 0; padding: 2rem;
               line-height: 1.5; }
        main, header { max-width: 60rem; margin: 0 auto; }
        h1 { font-size: 1.75rem; margin: 0 0 1rem; }
        h2 { font-size: 1.25rem; margin: 2rem 0 0.5rem; border-bottom: 1px solid #e3e3e3;
             padding-bottom: 0.25rem; }
        h3 { font-size: 1rem; margin: 1.5rem 0 0.5rem; font-weight: 600; }
        .provenance { border: 1px solid #e3e3e3; border-radius: 6px; padding: 1rem 1.25rem;
                      background: #fafafa; margin-bottom: 1.5rem; }
        .provenance dl { display: grid; grid-template-columns: max-content 1fr; gap: 0.35rem 1rem;
                         margin: 0; }
        .provenance dt { font-weight: 600; color: #4a4a4a; }
        .provenance dd { margin: 0; }
        .narrative { color: #4a4a4a; margin: 0 0 1rem; }
        table { border-collapse: collapse; width: 100%; margin-bottom: 1rem; }
        th, td { text-align: left; padding: 0.4rem 0.6rem; border-bottom: 1px solid #e3e3e3;
                 vertical-align: top; }
        th { background: #f4f4f4; font-weight: 600; }
        .chart { display: grid; grid-template-columns: max-content 1fr max-content;
                 gap: 0.25rem 0.75rem; align-items: center; margin-bottom: 1rem; }
        .chart .label { color: #4a4a4a; }
        .chart .track { background: #efefef; border-radius: 3px; height: 0.9rem; }
        .chart .bar { background: #4a6fa5; border-radius: 3px; height: 100%; }
        .chart .value { font-variant-numeric: tabular-nums; }
        @media print {
          body { padding: 0; }
          tr, .chart { break-inside: avoid; }
          h2 { break-after: avoid; }
        }

        """.ReplaceLineEndings("\n");

    public ReportFormat Format => ReportFormat.HTML;

    public string ContentType => "text/html; charset=utf-8";

    public string FileExtension => "html";

    public byte[] Render(ReportDocument document)
    {
        var model = document.Report;
        var output = new StringBuilder()
            .Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n")
            .Append("<meta charset=\"utf-8\">\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<title>").Append(Text(model.Title)).Append("</title>\n")
            .Append("<style>\n").Append(Style).Append("</style>\n")
            .Append("</head>\n<body>\n")
            .Append("<header>\n<h1>").Append(Text(model.Title)).Append("</h1>\n");
        Provenance(output, document.HeaderBlock());
        output.Append("</header>\n<main>\n");

        foreach (var section in model.Sections)
        {
            output.Append("<section>\n<h2>").Append(Text(section.Heading)).Append("</h2>\n");
            if (section.Narrative is { } narrative)
            {
                output.Append("<p class=\"narrative\">").Append(Text(narrative)).Append("</p>\n");
            }

            if (section.Table is { } table)
            {
                Table(output, table);
            }

            foreach (var series in section.Series)
            {
                Chart(output, series);
            }

            output.Append("</section>\n");
        }

        output.Append("</main>\n</body>\n</html>\n");
        return Encoding.UTF8.GetBytes(output.ToString());
    }

    private static void Provenance(StringBuilder output, IReadOnlyList<ReportModel.Entry> entries)
    {
        output.Append("<div class=\"provenance\">\n<dl>\n");
        foreach (var entry in entries)
        {
            output.Append("<dt>").Append(Text(entry.Label)).Append("</dt>\n")
                .Append("<dd>").Append(Text(entry.Value)).Append("</dd>\n");
        }

        output.Append("</dl>\n</div>\n");
    }

    private static void Table(StringBuilder output, ReportModel.Table table)
    {
        output.Append("<table>\n<thead>\n<tr>");
        foreach (var column in table.Columns)
        {
            output.Append("<th>").Append(Text(column)).Append("</th>");
        }

        output.Append("</tr>\n</thead>\n<tbody>\n");
        foreach (var row in table.Rows)
        {
            output.Append("<tr>");
            foreach (var value in row)
            {
                output.Append("<td>").Append(Cell(value)).Append("</td>");
            }

            output.Append("</tr>\n");
        }

        output.Append("</tbody>\n</table>\n");
    }

    // Each bar is scaled against the series' largest value, never a total: a series need not be parts of a whole.
    // Nothing to scale by draws no bar, since a browser draws "width: NaN%" full.
    private static void Chart(StringBuilder output, ReportModel.Series series)
    {
        output.Append("<h3>").Append(Text(series.Name)).Append("</h3>\n<div class=\"chart\">\n");

        var max = series.Points.Select(point => point.Value).DefaultIfEmpty().Max();
        foreach (var point in series.Points)
        {
            var width = max <= 0
                ? "0"
                : Math.Round(point.Value * 100m / max, 1, MidpointRounding.AwayFromZero)
                    .ToString("0.0", CultureInfo.InvariantCulture);
            output.Append("<div class=\"label\">").Append(Text(point.Label)).Append("</div>\n")
                .Append("<div class=\"track\"><div class=\"bar\" style=\"width: ").Append(width).Append("%\"></div></div>\n")
                .Append("<div class=\"value\">").Append(ReportFigures.Count(point.Value)).Append("</div>\n");
        }

        output.Append("</div>\n");
    }

    private static string Cell(string value) => string.IsNullOrWhiteSpace(value) ? "—" : Text(value);

    // The one way a string reaches the output. Quotes too, so that a later move into an attribute stays safe.
    private static string Text(string value) => value
        .Replace("&", "&amp;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;")
        .Replace("\"", "&quot;")
        .Replace("'", "&#39;");
}
