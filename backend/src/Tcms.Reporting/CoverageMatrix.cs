using System.Globalization;
using System.Text.RegularExpressions;

namespace Tcms.Reporting;

/// <summary>
/// The coverage matrix's reading of one page, the Java <c>CoverageMatrixReport</c>'s spine, ladder and sections: the
/// document's headings in order, its statements as rows under them, and the count of each coverage state. A statement is a
/// list item, or any block some case already verifies; prose nobody linked is context, not a gap.
/// </summary>
internal static partial class CoverageMatrix
{
    private const string Preamble = "(before the first heading)";

    private const string CoverageHeading = "Coverage";

    /// <summary>Where a statement's text is cut: here and never in a renderer, so screen and export cannot disagree.</summary>
    private const int StatementLimit = 160;

    // What Java's trim() removes: the space and every control character below it, and no other Unicode space.
    private static readonly char[] TrimmedByJava = [.. Enumerable.Range(0, ' ' + 1).Select(code => (char)code)];

    /// <summary>Declaration order is the summary table's row order.</summary>
    private enum State
    {
        Verified,
        Failing,
        NotRun,
        NotCovered,
    }

    /// <param name="blocks">The page's blocks in page order.</param>
    /// <param name="verifying">The cases that verify each linked block.</param>
    /// <param name="labels">A case missing here prints its id: the link records a claim the report must not lose.</param>
    /// <param name="latest">A case missing here has never been run.</param>
    public static Reading Read(
        IReadOnlyList<BlockRow> blocks,
        IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> verifying,
        IReadOnlyDictionary<Guid, CaseLabel> labels,
        IReadOnlyDictionary<Guid, LatestResult> latest)
    {
        var chapters = Chapters(blocks, verifying);
        State[] states =
        [
            .. chapters.SelectMany(chapter => chapter.Statements)
                .Select(statement => StateOf(verifying.GetValueOrDefault(statement.Id, []), latest)),
        ];

        return new Reading(
            states.Length,
            states.Count(state => state != State.NotCovered),
            [Summary(states), .. chapters.Select(chapter => ChapterSection(chapter, verifying, labels, latest))]);
    }

    /// <summary>
    /// One chapter per heading, kept even with no statements so the report stays the document. Statements above the first
    /// heading get a chapter of their own rather than a section they are not in.
    /// </summary>
    private static List<Chapter> Chapters(
        IReadOnlyList<BlockRow> blocks, IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> verifying)
    {
        var chapters = new List<Chapter>();
        foreach (var block in blocks)
        {
            if (block.BlockType == "heading")
            {
                chapters.Add(new Chapter(HeadingLabel(block), []));
            }
            else if (block.BlockType == "list" || verifying.ContainsKey(block.Id))
            {
                if (chapters.Count == 0)
                {
                    chapters.Add(new Chapter(Preamble, []));
                }

                chapters[^1].Statements.Add(block);
            }
        }

        return chapters;
    }

    /// <summary>The depth is carried as leading dots: the model's sections are a flat list.</summary>
    private static string HeadingLabel(BlockRow block)
    {
        var depth = Math.Clamp(block.Level ?? 1, 1, 6);
        var text = string.IsNullOrWhiteSpace(block.Text) ? "(untitled heading)" : block.Text.Trim(TrimmedByJava);
        return string.Concat(Enumerable.Repeat("· ", depth - 1)) + text;
    }

    /// <summary>Failing outranks verified: one red case among four green ones is not a verified statement.</summary>
    private static State StateOf(IReadOnlyList<Guid> cases, IReadOnlyDictionary<Guid, LatestResult> latest)
    {
        if (cases.Count == 0)
        {
            return State.NotCovered;
        }

        LatestResult[] recorded = [.. cases.Where(latest.ContainsKey).Select(caseId => latest[caseId])];
        if (recorded.Length == 0)
        {
            return State.NotRun;
        }

        return recorded.All(result => result.CountsAsPass) ? State.Verified : State.Failing;
    }

    private static string LabelOf(State state) => state switch
    {
        State.Verified => "Verified",
        State.Failing => "Failing",
        State.NotRun => "Not run",
        _ => "Not covered",
    };

    private static ReportModel.Section Summary(IReadOnlyList<State> states)
    {
        if (states.Count == 0)
        {
            return ReportModel.Section.Text(
                CoverageHeading,
                "This document contains no statements a test case can be linked to. Coverage is "
                    + "reported over list items and any block somebody has already linked — "
                    + "a page of prose alone has nothing to cover, which is not the same as "
                    + "being uncovered.");
        }

        (string Label, long Statements)[] ladder =
        [
            .. Enum.GetValues<State>().Select(state => (LabelOf(state), (long)states.Count(each => each == state))),
        ];

        return new ReportModel.Section(
            CoverageHeading,
            $"Shares are of the {ReportFigures.Count(states.Count)} statement{ReportFigures.Plural(states.Count)}"
                + " in this document — not of the cases that verify them, and not of the "
                + "project's cases. A statement is failing if any one of its cases last "
                + "failed, so a requirement four cases prove and one disproves is counted "
                + "as failing.",
            new ReportModel.Table(
                ["State", "Statements", "Share"],
                [.. ladder.Select(rung => (IReadOnlyList<string>)
                    [rung.Label, ReportFigures.Count(rung.Statements), ReportFigures.Share(rung.Statements, states.Count)])]),
            [new("Statements by coverage state", [.. ladder.Select(rung => new ReportModel.Point(rung.Label, rung.Statements))])]);
    }

    /// <summary>A statement several cases verify is several rows with its text repeated, so no cell is left blank.</summary>
    private static ReportModel.Section ChapterSection(
        Chapter chapter,
        IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> verifying,
        IReadOnlyDictionary<Guid, CaseLabel> labels,
        IReadOnlyDictionary<Guid, LatestResult> latest)
    {
        if (chapter.Statements.Count == 0)
        {
            return ReportModel.Section.Text(
                chapter.Heading,
                "No statements under this heading. Coverage is reported over list items and any "
                    + "block already linked to a case.");
        }

        var rows = new List<IReadOnlyList<string>>();
        foreach (var statement in chapter.Statements)
        {
            var text = StatementText(statement);
            var cases = verifying.GetValueOrDefault(statement.Id, []);
            if (cases.Count == 0)
            {
                rows.Add([text, "—", LabelOf(State.NotCovered), "—"]);
                continue;
            }

            rows.AddRange(cases.Select(caseId => Evidence(text, caseId, labels, latest.GetValueOrDefault(caseId))));
        }

        return ReportModel.Section.Of(
            chapter.Heading, null, new ReportModel.Table(["Statement", "Case", "Last result", "Last run"], rows));
    }

    private static IReadOnlyList<string> Evidence(
        string statement, Guid caseId, IReadOnlyDictionary<Guid, CaseLabel> labels, LatestResult? result) =>
    [
        statement,
        labels.TryGetValue(caseId, out var label) ? label.Display : caseId.ToString(),
        result?.StatusKind ?? LabelOf(State.NotRun),
        result?.ExecutedAt is { } at ? at.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "—",
    ];

    /// <summary>On one line and bounded. A linked block with no words says where it is, so it can be found.</summary>
    private static string StatementText(BlockRow block)
    {
        var text = JavaWhitespace().Replace(block.Text, " ").Trim(TrimmedByJava);
        if (text.Length == 0)
        {
            return FormattableString.Invariant($"(empty block at position {block.Position})");
        }

        return text.Length <= StatementLimit ? text : text[..(StatementLimit - 1)].Trim(TrimmedByJava) + "…";
    }

    [GeneratedRegex(@"[ \t\n\x0B\f\r]+")]
    private static partial Regex JavaWhitespace();

    /// <summary>What one page reads as: the statement counts the header prints, and the sections.</summary>
    internal sealed record Reading(long Statements, long Covered, IReadOnlyList<ReportModel.Section> Sections);

    private sealed record Chapter(string Heading, List<BlockRow> Statements);
}
