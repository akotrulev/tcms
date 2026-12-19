using System.Text;
using Tcms.Http.Contract;

namespace Tcms.Repository.Features;

internal static partial class GherkinScenarios
{
    private const string StepIndent = "    ";
    private const string BlockIndent = "  ";

    /// <summary>
    /// One saved case as canonical <c>.feature</c> text. A case with NO step rows and a stored scenario renders that blob verbatim: it is the
    /// un-migrated population §255 left behind, and an empty <c>Scenario:</c> would tell the reader the case has no procedure when the product is
    /// still showing them one. The suite name is the Feature (the grouping a Cucumber report keys on); an unfiled case falls back to its own key.
    /// </summary>
    public static string Render(TestCase view)
    {
        ArgumentNullException.ThrowIfNull(view);
#pragma warning disable CS0612 // The contract marks gherkinSource deprecated (§255); a case with no step rows still has its procedure only there.
        if (view.Steps.Count == 0 && view.GherkinSource is { } stored)
        {
            return stored;
        }
#pragma warning restore CS0612

        return Document(
            view.SuiteName ?? view.Key,
            view.AutomationTags,
            Bodies(view.Preconditions),
            view.Title,
            view.Objective,
            [.. view.Steps.Select(StepOf)],
            Bodies(view.Postconditions));
    }

    /// <summary>
    /// The UNSAVED case as canonical text — <see cref="Render(TestCase)"/>'s twin over the shape the editor holds, through the same
    /// <c>Document</c>, so what the Write surface shows is byte-for-byte what <c>GET …/feature</c> serves once the case is saved. The caller resolves
    /// the three things the request cannot answer for itself: the suite's name (null for an unfiled case, whose saved render falls back to the key an
    /// unsaved case does not have, so the header renders bare), and the bodies of the library conditions the request names.
    /// </summary>
    public static string RenderInput(
        string? featureName,
        string? title,
        string? objective,
        IReadOnlyList<string> automationTags,
        IReadOnlyList<GherkinStep> steps,
        IReadOnlyList<IReadOnlyList<string>> preconditions,
        IReadOnlyList<IReadOnlyList<string>> postconditions) =>
        Document(featureName, automationTags, preconditions, title, objective, steps, postconditions);

    /// <summary>The same render over a parse result — what makes the round trip assertable.</summary>
    public static string Render(GherkinParsed parsed, string? featureName)
    {
        ArgumentNullException.ThrowIfNull(parsed);
        return Document(featureName, parsed.Tags, [.. parsed.Background.Select(step => step.Body)], parsed.Title, parsed.Objective, parsed.Steps, []);
    }

    private static string Document(
        string? featureName,
        IReadOnlyList<string> tags,
        IReadOnlyList<IReadOnlyList<string>> background,
        string? title,
        string? objective,
        IReadOnlyList<GherkinStep> steps,
        IReadOnlyList<IReadOnlyList<string>> postconditions)
    {
        var output = new StringBuilder();
        if (tags.Count > 0)
        {
            output.Append(string.Join(' ', tags.Select(tag => "@" + tag))).Append('\n');
        }

        output.Append("Feature: ").Append(featureName ?? string.Empty).Append('\n');

        if (background.Count > 0)
        {
            output.Append("\n  Background:\n");
            foreach (var line in background.SelectMany(body => body))
            {
                output.Append(StepIndent).Append(line).Append('\n');
            }
        }

        output.Append("\n  Scenario:");
        if (!string.IsNullOrWhiteSpace(title))
        {
            output.Append(' ').Append(title);
        }

        output.Append('\n');
        if (!string.IsNullOrWhiteSpace(objective))
        {
            foreach (var line in objective.Split('\n'))
            {
                output.Append(StepIndent).Append(line).Append('\n');
            }
        }

        foreach (var step in steps)
        {
            foreach (var line in StepLines(step))
            {
                output.Append(StepIndent).Append(line).Append('\n');
            }

            Annotation(output, ExpectedPrefix, step.ExpectedResult);
            Annotation(output, DataPrefix, step.TestData);
        }

        if (postconditions.Count > 0)
        {
            // Gherkin has no postcondition construct, so they leave as comments, which the parser reads back as nothing, deliberately: a case's
            // POST conditions are not steps and must not return as rows. The block exists so the text is not a lossy view for a human reading it.
            output.Append('\n').Append(StepIndent).Append(PostconditionsHeader).Append('\n');
            foreach (var line in postconditions.SelectMany(body => body))
            {
                output.Append(StepIndent).Append(ContinuationPrefix).Append(line).Append('\n');
            }
        }

        return output.ToString();
    }

    /// <summary>
    /// One step's lines, indented relative to the step rather than to the file. The same list is a scenario step (indented once more by the caller)
    /// and a Background step's condition body, which keeps a parsed Background and a rendered one the same text.
    /// </summary>
    private static List<string> StepLines(GherkinStep step)
    {
        var lines = new List<string>();
        var keyword = step.Keyword is { Length: > 0 } word ? word[0] + word[1..].ToLowerInvariant() : "*";
        lines.Add(keyword + " " + step.Action);

        if (step.DocString is { } docString)
        {
            lines.Add(BlockIndent + "\"\"\"");
            lines.AddRange(docString.Split('\n').Select(line => BlockIndent + line.Replace("\"\"\"", "\\\"\\\"\\\"", StringComparison.Ordinal)));
            lines.Add(BlockIndent + "\"\"\"");
        }

        if (step.DataTable is { } table)
        {
            lines.AddRange(table.Select(row => BlockIndent + "| " + string.Join(" | ", row.Select(Cell)) + " |"));
        }

        return lines;
    }

    /// <summary>
    /// One cell, escaped per the Gherkin spec. The backslash goes first and it is not a style point: escaping the pipe first turns <c>a\b</c> into
    /// <c>a\\b</c> and then <c>a\\\\b</c>, so a cell containing a backslash would grow on every round trip.
    /// </summary>
    private static string Cell(string? value) =>
        value is null
            ? string.Empty
            : value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("|", "\\|", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);

    private static void Annotation(StringBuilder output, string prefix, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var lines = value.Split('\n');
        output.Append(StepIndent).Append(prefix).Append(' ').Append(lines[0]).Append('\n');
        foreach (var line in lines.Skip(1))
        {
            output.Append(StepIndent).Append(ContinuationPrefix).Append(line).Append('\n');
        }
    }

    private static GherkinStep StepOf(TestStep step) =>
        new(
            step.Keyword?.ToString(),
            step.Action,
            step.TestData,
            step.ExpectedResult,
            step.DocString,
            step.DataTable);

    private static List<IReadOnlyList<string>> Bodies(IReadOnlyList<CaseConditionRef> conditions) => [.. conditions.Select(condition => condition.Body)];
}
