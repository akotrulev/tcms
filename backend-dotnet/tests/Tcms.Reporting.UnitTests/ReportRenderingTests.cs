using System.Text;
using System.Text.Json;

namespace Tcms.Reporting.UnitTests;

/// <summary>The model, its three renderers and their registry — the Java <c>ReportRenderingTest</c>.</summary>
public static class ReportRenderingTests
{
    private const string RunId = "8b0f2c1e-0000-0000-0000-000000000001";

    // Every header value is findable and holds nothing a format escapes: "it appears verbatim" is then a fair question to
    // ask of all three. That is why the freshness sentence here drops the apostrophe the real one carries.
    private static readonly ReportHeader Heading = new(
        "run_summary",
        "A single run: status breakdown, progress per tester, and results by suite.",
        "Acme Industries",
        "ACME — Acme Web",
        "This report covers ACME — Acme Web in full and no other project.",
        "Dana Lead",
        "2026-08-04 14:03:22 UTC",
        "Live — computed directly from the project records as at 2026-08-04 14:03:22 UTC.",
        [new("runId", RunId)]);

    private static readonly ReportModel Summary = new(
        "Run summary — TR-1",
        [new("Pass rate (of recorded)", "50.0%")],
        [
            new(
                "Results",
                "Shares are of the 4 executions recorded in this run.",
                new ReportModel.Table(["Status", "Executions"], [["PASSED", "2"], ["FAILED", "1"]]),
                [new("Executions by status", [new("PASSED", 2)])]),
            ReportModel.Section.Text("Results by suite", "Nothing yet."),
        ]);

    private static readonly ReportDocument Document = new(Heading, Summary);

    private static ReportDocument DocumentOf(params ReportModel.Section[] sections) =>
        new(Heading, new ReportModel("t", [], sections));

    private static ReportModel.Section TableOf(IReadOnlyList<string> columns, params IReadOnlyList<string>[] rows) =>
        ReportModel.Section.Of("S", null, new ReportModel.Table(columns, rows));

    private static string Rendered(ReportFormat format, ReportDocument document)
    {
        IReportRenderer renderer = format switch
        {
            ReportFormat.MD => new MarkdownReportRenderer(),
            ReportFormat.HTML => new HtmlReportRenderer(),
            _ => new JsonReportRenderer(),
        };
        return Encoding.UTF8.GetString(renderer.Render(document));
    }

    [TestFixture]
    public sealed class Model
    {
        [Test]
        public void Should_RefuseTheTable_When_ARowIsNarrowerThanItsColumns() =>
            Assert.That(
                () => new ReportModel.Table(["Status", "Executions"], [["PASSED"]]),
                Throws.ArgumentException.With.Message.Contains("2 columns"));

        [Test]
        public void Should_KeepItsSections_When_TheListItWasBuiltFromIsCleared()
        {
            var sections = Summary.Sections.ToList();
            var model = new ReportModel("t", [], sections);

            sections.Clear();

            Assert.That(model.Sections, Has.Count.EqualTo(2));
        }

        [Test]
        public void Should_KeepEveryOtherList_When_TheListItWasBuiltFromIsCleared()
        {
            var metadata = new List<ReportModel.Entry> { new("a", "b") };
            var columns = new List<string> { "Status" };
            var cells = new List<string> { "PASSED" };
            var rows = new List<IReadOnlyList<string>> { cells };
            var points = new List<ReportModel.Point> { new("PASSED", 1) };
            var series = new List<ReportModel.Series> { new("s", points) };
            var selection = new List<ReportModel.Entry> { new("runId", RunId) };
            var model = new ReportModel("t", metadata, []);
            var table = new ReportModel.Table(columns, rows);
            var section = new ReportModel.Section("S", null, table, series);
            var header = new ReportHeader("t", "d", "c", "p", "n", "w", "a", "f", selection);

            metadata.Clear();
            columns.Clear();
            cells.Clear();
            rows.Clear();
            points.Clear();
            series.Clear();
            selection.Clear();

            Assert.Multiple(() =>
            {
                Assert.That(model.Metadata, Has.Count.EqualTo(1));
                Assert.That(table.Columns, Has.Count.EqualTo(1));
                Assert.That(table.Rows.SelectMany(row => row), Is.EqualTo(new[] { "PASSED" }));
                Assert.That(section.Series.Single().Points, Has.Count.EqualTo(1));
                Assert.That(header.Selection, Has.Count.EqualTo(1));
            });
        }
    }

    [TestFixture]
    public sealed class Markdown
    {
        private static string Render(ReportDocument document) => Rendered(ReportFormat.MD, document);

        [Test]
        public void Should_NotOpenAColumn_When_ACellHoldsAPipe()
        {
            var text = Render(DocumentOf(TableOf(["Name", "Count"], ["Pass | with comment", "3"])));

            Assert.That(text, Does.Contain("| Pass \\| with comment | 3 |"));
        }

        [TestCase("two\nlines")]
        [TestCase("two\r\nlines")]
        [TestCase("two\rlines")]
        public void Should_KeepTheRowWhole_When_ACellHoldsALineBreak(string value) =>
            Assert.That(Render(DocumentOf(TableOf(["Name"], [value]))), Does.Contain("\n| two lines |\n"));

        [TestCase("")]
        [TestCase("  ")]
        public void Should_WriteAnEmDash_When_ACellIsBlank(string value) =>
            Assert.That(Render(DocumentOf(TableOf(["Name"], [value]))), Does.Contain("\n| — |\n"));

        [Test]
        public void Should_RuleEveryColumn_When_ATableIsWritten() =>
            Assert.That(
                Render(DocumentOf(TableOf(["Status", "Executions"], ["PASSED", "2"]))),
                Does.EndWith("\n| Status | Executions |\n| --- | --- |\n| PASSED | 2 |\n\n"));

        [Test]
        public void Should_WriteATableOfLabelsAndValues_When_ASectionHasASeries() =>
            Assert.That(
                Render(Document),
                Does.Contain("### Executions by status\n\n| Label | Value |\n| --- | ---: |\n| PASSED | 2 |\n"));

        [Test]
        public void Should_WriteTheWholeModel_When_Rendered()
        {
            var text = Render(Document);

            Assert.Multiple(() =>
            {
                Assert.That(text, Does.StartWith("# Run summary — TR-1\n"));
                Assert.That(text, Does.Contain("- **Pass rate (of recorded):** 50.0%\n"));
                Assert.That(text, Does.Contain("## Results\n\nShares are of the 4 executions recorded in this run.\n\n"));
                Assert.That(text, Does.Contain("| Status | Executions |"));
                Assert.That(text, Does.Contain("## Results by suite\n\nNothing yet."));
            });
        }

        [Test]
        public void Should_EndLinesWithALineFeedAlone_When_Rendered() =>
            Assert.That(Render(Document), Does.Not.Contain("\r"));
    }

    [TestFixture]
    public sealed class Json
    {
        private static JsonElement Parsed() => JsonDocument.Parse(Rendered(ReportFormat.JSON, Document)).RootElement;

        [Test]
        public void Should_HoldTheWholeModel_When_ReadBack()
        {
            var report = Parsed().GetProperty("report");

            var section = report.GetProperty("sections")[0];
            Assert.Multiple(() =>
            {
                Assert.That(report.GetProperty("title").GetString(), Is.EqualTo("Run summary — TR-1"));
                Assert.That(report.GetProperty("sections").GetArrayLength(), Is.EqualTo(2));
                Assert.That(section.GetProperty("table").GetProperty("rows")[0][0].GetString(), Is.EqualTo("PASSED"));
                Assert.That(section.GetProperty("series")[0].GetProperty("points")[0].GetProperty("value").GetInt64(), Is.EqualTo(2));
            });
        }

        [Test]
        public void Should_NameTheMembersAsTheJavaRecordsDo_When_Rendered()
        {
            static string[] Names(JsonElement element) => [.. element.EnumerateObject().Select(member => member.Name)];

            var root = Parsed();

            var section = root.GetProperty("report").GetProperty("sections")[0];
            Assert.Multiple(() =>
            {
                Assert.That(Names(root), Is.EqualTo(new[] { "header", "report" }));
                Assert.That(
                    Names(root.GetProperty("header")),
                    Is.EqualTo(new[]
                    {
                        "reportType", "description", "company", "projectScope", "scopeNote", "generatedBy", "generatedAt",
                        "dataFreshness", "selection",
                    }));
                Assert.That(Names(root.GetProperty("report")), Is.EqualTo(new[] { "title", "metadata", "sections" }));
                Assert.That(Names(section), Is.EqualTo(new[] { "heading", "narrative", "table", "series" }));
                Assert.That(Names(section.GetProperty("table")), Is.EqualTo(new[] { "columns", "rows" }));
                Assert.That(Names(section.GetProperty("series")[0]), Is.EqualTo(new[] { "name", "points" }));
                Assert.That(Names(section.GetProperty("series")[0].GetProperty("points")[0]), Is.EqualTo(new[] { "label", "value" }));
            });
        }

        [Test]
        public void Should_WriteNull_When_ASectionHasNoTable() =>
            Assert.That(
                Parsed().GetProperty("report").GetProperty("sections")[1].GetProperty("table").ValueKind,
                Is.EqualTo(JsonValueKind.Null));

        [Test]
        public void Should_CarryTheHeader_When_Rendered()
        {
            var header = Parsed().GetProperty("header");

            Assert.Multiple(() =>
            {
                Assert.That(header.GetProperty("reportType").GetString(), Is.EqualTo("run_summary"));
                Assert.That(header.GetProperty("generatedBy").GetString(), Is.EqualTo("Dana Lead"));
                Assert.That(header.GetProperty("selection")[0].GetProperty("label").GetString(), Is.EqualTo("runId"));
            });
        }

        [Test]
        public void Should_IndentWithALineFeedAlone_When_Rendered()
        {
            var text = Rendered(ReportFormat.JSON, Document);

            Assert.Multiple(() =>
            {
                Assert.That(text, Does.StartWith("{\n  \"header\": {\n"));
                Assert.That(text, Does.Not.Contain("\r"));
            });
        }

        [Test]
        public void Should_GiveTheSameBytes_When_RenderedTwice()
        {
            var first = new JsonReportRenderer().Render(Document);

            Assert.That(new JsonReportRenderer().Render(Document), Is.EqualTo(first));
        }
    }

    [TestFixture]
    public sealed class Html
    {
        private const string Hostile = "<img src=x onerror=alert(1)>";
        private const string Escaped = "&lt;img src=x onerror=alert(1)&gt;";

        private static string Render(ReportDocument document) => Rendered(ReportFormat.HTML, document);

        private static ReportDocument HostileDocument() => new(
            new ReportHeader(Hostile, Hostile, Hostile, Hostile, Hostile, Hostile, Hostile, Hostile, [new(Hostile, Hostile)]),
            new ReportModel(
                Hostile,
                [new(Hostile, Hostile)],
                [
                    new(
                        Hostile,
                        Hostile,
                        new ReportModel.Table([Hostile], [[Hostile]]),
                        [new(Hostile, [new(Hostile, 2)])]),
                ]));

        // Twenty positions: the title twice, the eight header values, the selection's label and value, the metadata pair,
        // then a heading, a narrative, a column, a cell, a series name and a point label.
        [Test]
        public void Should_EscapeEveryPosition_When_EveryStringIsMarkup()
        {
            var text = Render(HostileDocument());

            Assert.Multiple(() =>
            {
                Assert.That(text, Does.Not.Contain("<img"));
                Assert.That(text.Split(Escaped), Has.Length.EqualTo(21));
            });
        }

        [Test]
        public void Should_EscapeExactlyTheFiveCharacters_When_AValueHoldsThem() =>
            Assert.That(
                Render(DocumentOf(TableOf(["Name"], ["&<>\"' é — ✓"]))),
                Does.Contain("<td>&amp;&lt;&gt;&quot;&#39; é — ✓</td>"));

        [TestCase("http://")]
        [TestCase("https://")]
        [TestCase("<script")]
        [TestCase("<link")]
        [TestCase("<img")]
        public void Should_NeedNoNetwork_When_Rendered(string reference) =>
            Assert.That(Render(Document), Does.Not.Contain(reference));

        [Test]
        public void Should_WriteTheWholeDocument_When_Rendered()
        {
            var text = Render(Document);

            Assert.Multiple(() =>
            {
                Assert.That(text, Does.StartWith("<!DOCTYPE html>\n"));
                Assert.That(text, Does.Contain("<title>Run summary — TR-1</title>"));
                Assert.That(text, Does.Contain("<style>\n:root { color-scheme: light; }\n"));
                Assert.That(text, Does.Contain("  h2 { break-after: avoid; }\n}\n</style>\n"));
                Assert.That(text, Does.Contain("<dt>Generated by</dt>\n<dd>Dana Lead</dd>"));
                Assert.That(text, Does.Contain("<h2>Results</h2>\n<p class=\"narrative\">Shares are of the 4 executions"));
                Assert.That(text, Does.Contain("<th>Status</th><th>Executions</th>"));
                Assert.That(text, Does.Contain("<td>PASSED</td><td>2</td>"));
            });
        }

        [Test]
        public void Should_DrawABarAndPrintItsNumber_When_ASectionHasASeries()
        {
            var text = Render(Document);

            Assert.Multiple(() =>
            {
                Assert.That(text, Does.Contain("<h3>Executions by status</h3>"));
                Assert.That(text, Does.Contain("style=\"width: 100.0%\""));
                Assert.That(text, Does.Contain("<div class=\"value\">2</div>"));
            });
        }

        [TestCase(1, 16, "6.3")]
        [TestCase(1, 3, "33.3")]
        [TestCase(0, 3, "0.0")]
        [TestCase(0, 0, "0")]
        public void Should_ScaleTheBarAgainstTheLargestValue_When_Drawn(long value, long largest, string width)
        {
            var series = new ReportModel.Series("s", [new("subject", value), new("largest", largest)]);

            var text = Render(DocumentOf(new ReportModel.Section("S", null, null, [series])));

            Assert.That(
                text,
                Does.Contain($"<div class=\"label\">subject</div>\n<div class=\"track\"><div class=\"bar\" style=\"width: {width}%\">"));
        }

        [Test]
        public void Should_DrawAnEmptyChart_When_ASeriesHasNoPoints() =>
            Assert.That(
                Render(DocumentOf(new ReportModel.Section("S", null, null, [new ReportModel.Series("s", [])]))),
                Does.Contain("<h3>s</h3>\n<div class=\"chart\">\n</div>\n"));

        [TestCase("")]
        [TestCase("  ")]
        public void Should_WriteAnEmDash_When_ACellIsBlank(string value) =>
            Assert.That(Render(DocumentOf(TableOf(["Name"], [value]))), Does.Contain("<td>—</td>"));

        [Test]
        public void Should_GiveTheSameBytes_When_RenderedTwice()
        {
            var first = new HtmlReportRenderer().Render(Document);

            Assert.That(new HtmlReportRenderer().Render(Document), Is.EqualTo(first));
        }

        [Test]
        public void Should_EndLinesWithALineFeedAlone_When_Rendered() =>
            Assert.That(Render(Document), Does.Not.Contain("\r"));
    }

    [TestFixture]
    public sealed class Header
    {
        private static readonly ReportFormat[] Shipped = [ReportFormat.MD, ReportFormat.HTML, ReportFormat.JSON];

        // Computed over the record's own members, so a line added to the header is asked of every format.
        private static IEnumerable<TestCaseData> EveryLineInEveryFormat() =>
            from format in Shipped
            from member in typeof(ReportHeader).GetProperties()
            where member.PropertyType == typeof(string)
            select new TestCaseData(format, member.Name);

        [TestCaseSource(nameof(EveryLineInEveryFormat))]
        public void Should_PrintTheHeaderValue_When_Rendered(ReportFormat format, string member) =>
            Assert.That(
                Rendered(format, Document),
                Does.Contain((string)typeof(ReportHeader).GetProperty(member)!.GetValue(Heading)!));

        [TestCaseSource(nameof(Shipped))]
        public void Should_PrintTheSelectionTheJobCarried_When_Rendered(ReportFormat format)
        {
            var text = Rendered(format, Document);

            Assert.Multiple(() =>
            {
                Assert.That(text, Does.Contain("runId"));
                Assert.That(text, Does.Contain(RunId));
            });
        }

        [Test]
        public void Should_ReadProvenanceThenSelectionThenMetadata_When_TheBlockIsAssembled() =>
            Assert.That(
                Document.HeaderBlock().Select(entry => entry.Label),
                Is.EqualTo(new[]
                {
                    "Report", "Report type", "Company", "Project scope", "Scope", "Generated by", "Generated at",
                    "Data freshness", "Selection — runId", "Pass rate (of recorded)",
                }));

        [Test]
        public void Should_NotDisplaceAProvenanceLine_When_AParameterIsNamedLikeOne()
        {
            var header = new ReportHeader("t", "d", "Acme Industries", "p", "n", "w", "a", "f", [new("Company", "Somebody Else Ltd")]);

            var block = new ReportDocument(header, Summary).HeaderBlock();

            Assert.That(
                block.Where(entry => entry.Label.EndsWith("Company", StringComparison.Ordinal)),
                Is.EqualTo(new ReportModel.Entry[] { new("Company", "Acme Industries"), new("Selection — Company", "Somebody Else Ltd") }));
        }
    }

    [TestFixture]
    public sealed class Registries
    {
        private static ReportRenderers Shipped() =>
            new([new MarkdownReportRenderer(), new JsonReportRenderer(), new HtmlReportRenderer()]);

        [Test]
        public void Should_ListTheFormatsThatHaveARenderer_When_Asked() =>
            Assert.That(Shipped().Supported, Is.EqualTo(new[] { ReportFormat.MD, ReportFormat.HTML, ReportFormat.JSON }));

        [TestCase(ReportFormat.MD, true)]
        [TestCase(ReportFormat.HTML, true)]
        [TestCase(ReportFormat.JSON, true)]
        [TestCase(ReportFormat.PDF, false)]
        [TestCase(ReportFormat.CSV, false)]
        [TestCase(ReportFormat.XLSX, false)]
        public void Should_SupportAFormat_When_ItHasARenderer(ReportFormat format, bool supported) =>
            Assert.That(Shipped().Supports(format), Is.EqualTo(supported));

        [TestCase(ReportFormat.MD, "text/markdown; charset=utf-8", "md")]
        [TestCase(ReportFormat.HTML, "text/html; charset=utf-8", "html")]
        [TestCase(ReportFormat.JSON, "application/json; charset=utf-8", "json")]
        public void Should_SayHowToServeTheFile_When_TheRendererIsRequired(ReportFormat format, string contentType, string extension)
        {
            var renderer = Shipped().Require(format);

            Assert.Multiple(() =>
            {
                Assert.That(renderer.ContentType, Is.EqualTo(contentType));
                Assert.That(renderer.FileExtension, Is.EqualTo(extension));
            });
        }

        [Test]
        public void Should_FindNoRenderer_When_TheFormatHasNone() =>
            Assert.That(Shipped().Find(ReportFormat.PDF), Is.Null);

        [Test]
        public void Should_Throw_When_AFormatWithNoRendererIsRequired() =>
            Assert.That(
                () => Shipped().Require(ReportFormat.PDF),
                Throws.InvalidOperationException.With.Message.EqualTo("No renderer for PDF, yet a job was accepted for it"));

        [Test]
        public void Should_Refuse_When_TwoRenderersClaimOneFormat() =>
            Assert.That(
                () => new ReportRenderers([new MarkdownReportRenderer(), new MarkdownReportRenderer()]),
                Throws.InvalidOperationException.With.Message.StartsWith("Two renderers claim MD: "));
    }

    [TestFixture]
    public sealed class Parameters
    {
        [Test]
        public void Should_NameTheParameter_When_ARequiredIdIsMissing() =>
            Assert.That(
                () => ReportParameters.None().RequireUuid("runId"),
                Throws.ArgumentException.With.Message.Contains("runId"));

        [Test]
        public void Should_SaySo_When_TheValueIsNotAnId() =>
            Assert.That(
                () => ReportParameters.Parse("""{"runId":"nope"}""").RequireUuid("runId"),
                Throws.ArgumentException.With.Message.Contains("not a valid id"));

        [Test]
        public void Should_Refuse_When_TheParametersAreAnArray() =>
            Assert.That(() => ReportParameters.Parse("[1,2]"), Throws.ArgumentException);

        [TestCase("")]
        [TestCase("{}")]
        public void Should_HoldNoParameters_When_TheObjectIsAbsentOrEmpty(string json) =>
            Assert.That(ReportParameters.Parse(json).Entries(), Is.Empty);
    }
}
