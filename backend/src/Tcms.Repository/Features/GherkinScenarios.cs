using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Gherkin;
using GherkinAst = Gherkin.Ast;

namespace Tcms.Repository.Features;

/// <summary>
/// <strong>The one Gherkin parser in this product, and its inverse</strong> (the Java <c>GherkinScenarios</c>): text in, step rows out
/// (<see cref="Parse"/>), and a case's rows out as canonical <c>.feature</c> text (<c>Render</c>, in the other part of this class).
/// </summary>
/// <remarks>
/// <para>
/// Pure: nothing here reads or writes a row, which is what lets the paste endpoint have no write path at all. The two consumers that do persist
/// (the backfill and the <c>.feature</c> import) call these same methods rather than each growing a parser.
/// </para>
/// <para>
/// <c>Parse ∘ Render ∘ Parse</c> is identity on the rows: every field a save keeps has a spelling in the text, including the two Gherkin has no
/// syntax for (<c>expectedResult</c> and <c>testData</c> become <c># expected:</c> / <c># data:</c> comments that <see cref="Parse"/> reads
/// back), and a case's <c>POST</c> conditions become a trailing <c># postconditions:</c> block that it deliberately does not.
/// </para>
/// <para>
/// A parse failure is a 400, never a 500. The .NET parser throws where the Java 42's returned an error envelope (plan 027 D28): the throw is
/// caught here, once, and becomes <see cref="GherkinSyntaxException"/>, the only failure this class raises. Parsing follows the file's
/// dialect (<c># language: de</c>); rendering is always English, because a case stores no language.
/// </para>
/// </remarks>
internal static partial class GherkinScenarios
{
    /// <summary>The paste cap, in bytes of UTF-8: it bounds what the server reads, and a 256 KiB cap in characters would be a 1 MiB read for non-ASCII text.</summary>
    public const int MaxPasteBytes = 256 * 1024;

    private const string ExpectedPrefix = "# expected:";
    private const string DataPrefix = "# data:";
    private const string PostconditionsHeader = "# postconditions:";

    /// <summary>A continuation of the comment above it — the one shape a multi-line value renders as.</summary>
    private const string ContinuationPrefix = "#   ";

    private static readonly GherkinDialectProvider Dialects = new("en");

    [GeneratedRegex(@"^\s*#\s*language\s*:\s*([A-Za-z0-9_-]+)\s*$")]
    private static partial Regex LanguageHeader();

    // =====================================================================
    // parse
    // =====================================================================

    /// <summary>
    /// Pasted text, read as the fields the case editor holds. A bare step list and a lone <c>Scenario:</c> block are not Gherkin documents (no
    /// <c>Feature:</c>), so the text is tried as written and only a text that produced <strong>no feature at all</strong> is retried inside a
    /// nameless wrapper of its own dialect. Wrapping a document that DID parse would bury its own <c>Feature:</c> line inside a synthetic scenario,
    /// where it reads as a description: a plausible success worse than the refusal it replaced. The refusal reported is always the unwrapped one,
    /// because its line numbers are the ones the author can see.
    /// </summary>
    /// <exception cref="GherkinSyntaxException">For each of the four refusals.</exception>
    public static GherkinParsed Parse(string? text)
    {
        var source = text ?? string.Empty;
        var direct = Attempt.Of(source);
        if (direct.Usable)
        {
            return Build(direct);
        }

        if (direct.Feature is null)
        {
            var wrapped = Attempt.Of(Wrap(source));
            if (wrapped.Usable)
            {
                return Build(wrapped);
            }
        }

        if (direct.Errors.Count > 0)
        {
            throw Refuse(direct.Errors[0]);
        }

        throw new GherkinSyntaxException(GherkinRefusal.Empty, "No steps found");
    }

    /// <summary>
    /// A whole <c>.feature</c> file, as the import reads it. No wrapping (a file that does not open with <c>Feature:</c> is not one this product can
    /// import); every scenario, with a refusal as DATA so an Outline in one file refuses one row and leaves the other thirty-nine files alone; and
    /// each scenario carries its own text, because the AST has no verbatim form and <c>imported_source</c> can only be cut from the original.
    /// A file with no <c>Feature:</c> and no syntax error answers a null name and no scenarios, which is the caller's "Feature has no name" row.
    /// </summary>
    /// <exception cref="GherkinSyntaxException"><c>Syntax</c> only: the first parse error with its line, the whole file being one refused row.</exception>
    public static ParsedFeature ParseFeature(string? text)
    {
        var source = text ?? string.Empty;
        var attempt = Attempt.Of(source);
        if (attempt.Errors.Count > 0)
        {
            throw Refuse(attempt.Errors[0]);
        }

        if (attempt.Feature is not { } feature)
        {
            return new ParsedFeature(null, []);
        }

        var dialect = DialectOf(feature.Language);
        var lines = source.Split('\n');
        var boundaries = ChildLines(feature);
        var featureBackground = BackgroundSteps(dialect, feature.Children.OfType<GherkinAst.Background>());

        var scenarios = new List<ParsedScenario>();
        foreach (var child in feature.Children)
        {
            switch (child)
            {
                case GherkinAst.Scenario scenario:
                    scenarios.Add(ScenarioOf(dialect, attempt.Comments, lines, boundaries, scenario, featureBackground, [], null, null, []));
                    break;
                case GherkinAst.Rule rule:
                    var ruleBackground = BackgroundSteps(dialect, rule.Children.OfType<GherkinAst.Background>());
                    var ruleTags = rule.Tags.Select(tag => WithoutAt(tag.Name)).ToList();
                    foreach (var scenario in rule.Children.OfType<GherkinAst.Scenario>())
                    {
                        scenarios.Add(ScenarioOf(
                            dialect, attempt.Comments, lines, boundaries, scenario, featureBackground, ruleBackground,
                            BlankToNull(rule.Name), Dedent(rule.Description), ruleTags));
                    }

                    break;
            }
        }

        return new ParsedFeature(BlankToNull(feature.Name), scenarios);
    }

    /// <summary>
    /// One scenario of a file, refusal included. The <c>Rule:</c> contributions are three and kept separate on purpose: its <c>Background:</c> steps
    /// attach AFTER the feature's, its name and description become a prefix on the objective rather than being dropped, and its tags join the case's.
    /// </summary>
    private static ParsedScenario ScenarioOf(
        GherkinDialect dialect,
        IReadOnlyList<GherkinAst.Comment> comments,
        string[] lines,
        IReadOnlyList<int> boundaries,
        GherkinAst.Scenario scenario,
        IReadOnlyList<BackgroundStep> featureBackground,
        IReadOnlyList<BackgroundStep> ruleBackground,
        string? ruleName,
        string? ruleDescription,
        IReadOnlyList<string> ruleTags)
    {
        var line = scenario.Location.Line;
        var endsBefore = boundaries.Where(at => at > line).DefaultIfEmpty(lines.Length + 1).Min();

        var tags = new List<string>();
        foreach (var tag in ruleTags.Concat(scenario.Tags.Select(tag => WithoutAt(tag.Name))))
        {
            AddOnce(tags, tag);
        }

        var refusal = IsOutline(dialect, scenario) ? "Scenario Outline is not supported yet" : null;
        return new ParsedScenario(
            BlankToNull(scenario.Name),
            line,
            ObjectiveOf(scenario, ruleName, ruleDescription),
            tags,
            [.. featureBackground, .. ruleBackground],
            refusal is null ? StepsOf(dialect, scenario, comments, endsBefore) : [],
            Slice(lines, line, endsBefore),
            refusal);
    }

    /// <summary>The scenario's description, with its enclosing <c>Rule:</c> written in front of it.</summary>
    private static string? ObjectiveOf(GherkinAst.Scenario scenario, string? ruleName, string? ruleDescription)
    {
        var own = Dedent(scenario.Description);
        if (ruleName is null)
        {
            return BlankToNull(own);
        }

        var prefix = new StringBuilder("Rule: ").Append(ruleName).Append('\n');
        if (!string.IsNullOrWhiteSpace(ruleDescription))
        {
            prefix.Append(ruleDescription).Append('\n');
        }

        prefix.Append('\n');
        return BlankToNull(own is null ? prefix.ToString().Trim() : prefix + own);
    }

    /// <summary>
    /// Every line a child of this feature begins on — scenarios, backgrounds, rules and a rule's own children. A scenario's text ends at the line
    /// before the next thing that starts: reading the step list instead would stop at the last step's FIRST line and cut off its doc string, its
    /// table and the <c># expected:</c> comment underneath it.
    /// </summary>
    private static List<int> ChildLines(GherkinAst.Feature feature)
    {
        var lines = new List<int>();
        foreach (var child in feature.Children)
        {
            lines.Add(child.Location.Line);
            if (child is GherkinAst.Rule rule)
            {
                lines.AddRange(rule.Children.Select(ruleChild => ruleChild.Location.Line));
            }
        }

        return lines;
    }

    /// <summary>Lines <c>[from, endsBefore)</c>, 1-based and inclusive of <c>from</c>, right-trimmed of blank lines.</summary>
    private static string Slice(string[] lines, int from, int endsBefore)
    {
        var last = Math.Min(endsBefore - 1, lines.Length);
        var taken = new List<string>(lines.Skip(from - 1).Take(Math.Max(0, last - (from - 1))));
        while (taken.Count > 0 && string.IsNullOrWhiteSpace(taken[^1]))
        {
            taken.RemoveAt(taken.Count - 1);
        }

        return string.Join('\n', taken);
    }

    /// <summary>One entry per Background STEP, in order (amendment AM1).</summary>
    private static List<BackgroundStep> BackgroundSteps(GherkinDialect dialect, IEnumerable<GherkinAst.Background> backgrounds)
    {
        var entries = new List<BackgroundStep>();
        foreach (var step in backgrounds.SelectMany(background => background.Steps))
        {
            var body = StepLines(ToStep(dialect, step));
            entries.Add(new BackgroundStep(body[0], body));
        }

        return entries;
    }

    /// <summary>
    /// One pass of the library over one text. <c>Usable</c> means <see cref="Build"/> can be run on it: no refusals, a feature, and at least one
    /// scenario. A document with a <c>Background:</c> and nothing else is deliberately not usable: it has no steps to become a procedure, and the
    /// caller then reports "No steps found" rather than an empty success.
    /// </summary>
    private sealed record Attempt(IReadOnlyList<ParseFailure> Errors, GherkinAst.GherkinDocument? Document)
    {
        public GherkinAst.Feature? Feature => Document?.Feature;

        public IReadOnlyList<GherkinAst.Comment> Comments => [.. Document?.Comments ?? []];

        public bool Usable => Errors.Count == 0 && Feature is { } feature && ScenariosOf(feature).Count > 0;

        public static Attempt Of(string source)
        {
            // A parser per call: the library's parser is mutable state and this is reached by every request thread.
            try
            {
                using var reader = new StringReader(source);
                return new Attempt([], new Parser().Parse(reader));
            }
            catch (CompositeParserException composite)
            {
                return new Attempt([.. composite.Errors.Select(failure => new ParseFailure(failure.Message, failure.Location))], null);
            }
            catch (ParserException single)
            {
                return new Attempt([new ParseFailure(single.Message, single.Location)], null);
            }
        }
    }

    private sealed record ParseFailure(string Message, GherkinAst.Location? Location);

    private static GherkinParsed Build(Attempt attempt)
    {
        var feature = attempt.Feature!;
        var dialect = DialectOf(feature.Language);
        var scenarios = ScenariosOf(feature);

        foreach (var outline in scenarios.Where(candidate => IsOutline(dialect, candidate)))
        {
            throw new GherkinSyntaxException(
                GherkinRefusal.Outline,
                $"Line {outline.Location.Line}: Scenario Outline is not supported yet — expand the examples into separate scenarios",
                outline.Location.Line);
        }

        if (scenarios.Count > 1)
        {
            // The SECOND scenario's line, not the first's: the first is the one the author is keeping, and a marker on it would call the half of
            // the paste that is fine the problem. The line to cut from is where the surplus starts.
            throw new GherkinSyntaxException(
                GherkinRefusal.ManyScenarios,
                string.Create(CultureInfo.InvariantCulture, $"This text holds {scenarios.Count} scenarios; paste one, or import the file"),
                scenarios[1].Location.Line);
        }

        var scenario = scenarios[0];
        if (!scenario.Steps.Any())
        {
            throw new GherkinSyntaxException(GherkinRefusal.Empty, "No steps found");
        }

        return new GherkinParsed(
            BlankToNull(scenario.Name),
            BlankToNull(Dedent(scenario.Description)),
            TagsOf(feature, scenario),
            BackgroundSteps(dialect, BackgroundsOf(feature)),
            StepsOf(dialect, scenario, attempt.Comments, int.MaxValue));
    }

    /// <summary>
    /// An Outline, by either of the two things that make one. The keyword alone is not enough (an Outline with its <c>Examples:</c> still to be
    /// written parses as one), and the examples alone are not either, since the keyword is what an author reads: neither half being absent may let a
    /// template through as an ordinary scenario, which would import <c>Given &lt;input&gt;</c> as a literal step.
    /// </summary>
    private static bool IsOutline(GherkinDialect dialect, GherkinAst.Scenario scenario) =>
        scenario.Examples.Any() || Matches(dialect.ScenarioOutlineKeywords, scenario.Keyword);

    /// <summary>A set, insertion-ordered: the same tag at both levels is one tag on the case, and the order is the file's so a re-render reproduces it.</summary>
    private static List<string> TagsOf(GherkinAst.Feature feature, GherkinAst.Scenario scenario)
    {
        var tags = new List<string>();
        foreach (var tag in feature.Tags.Concat(scenario.Tags))
        {
            AddOnce(tags, WithoutAt(tag.Name));
        }

        return tags;
    }

    private static List<GherkinStep> StepsOf(
        GherkinDialect dialect, GherkinAst.Scenario scenario, IReadOnlyList<GherkinAst.Comment> comments, int lastStepEndsAt)
    {
        var parsed = scenario.Steps.ToList();
        var annotations = StepComments(comments);
        var steps = new List<GherkinStep>(parsed.Count);
        for (var index = 0; index < parsed.Count; index++)
        {
            var step = ToStep(dialect, parsed[index]);
            steps.Add(step with
            {
                TestData = AnnotationFor(annotations, parsed, index, expected: false, lastStepEndsAt),
                ExpectedResult = AnnotationFor(annotations, parsed, index, expected: true, lastStepEndsAt),
            });
        }

        return steps;
    }

    /// <summary>
    /// The <c># expected:</c> or <c># data:</c> value belonging to one step, or null. Ownership is by position in the file: a comment belongs to the
    /// LAST step that begins at or above it, which is what makes it survive a block argument (the comment the renderer writes sits after a doc string
    /// or a table, not beside the step line). <paramref name="lastStepEndsAt"/> is the first line that is not part of this scenario, so a comment
    /// written above the NEXT scenario cannot be read as the last step's.
    /// </summary>
    private static string? AnnotationFor(
        IReadOnlyList<StepComment> annotations, List<GherkinAst.Step> steps, int index, bool expected, int lastStepEndsAt)
    {
        var from = steps[index].Location.Line;
        var until = index + 1 < steps.Count ? steps[index + 1].Location.Line : lastStepEndsAt;
        return annotations
            .Where(annotation => annotation.Expected == expected && annotation.Line > from && annotation.Line < until)
            .Select(annotation => annotation.Text)
            .FirstOrDefault();
    }

    /// <summary>One <c># expected:</c> / <c># data:</c> comment, with its continuation lines joined.</summary>
    private sealed record StepComment(int Line, bool Expected, string Text);

    private static List<StepComment> StepComments(IReadOnlyList<GherkinAst.Comment> comments)
    {
        var found = new List<StepComment>();
        bool? expected = null;
        var text = new StringBuilder();
        var line = 0;
        var previous = 0;

        foreach (var comment in comments)
        {
            var content = comment.Text.Trim();
            var at = comment.Location.Line;
            var isExpected = content.StartsWith(ExpectedPrefix, StringComparison.Ordinal);
            var isData = content.StartsWith(DataPrefix, StringComparison.Ordinal);

            if (isExpected || isData)
            {
                Flush(found, expected, line, text);
                expected = isExpected;
                line = at;
                text.Clear();
                text.Append(content[(isExpected ? ExpectedPrefix : DataPrefix).Length..].Trim());
            }
            else if (expected is not null && at == previous + 1 && comment.Text.TrimStart().StartsWith(ContinuationPrefix, StringComparison.Ordinal))
            {
                text.Append('\n').Append(content[1..].Trim());
            }
            else
            {
                Flush(found, expected, line, text);
                expected = null;
            }

            previous = at;
        }

        Flush(found, expected, line, text);
        return found;
    }

    private static void Flush(List<StepComment> found, bool? expected, int line, StringBuilder text)
    {
        if (expected is { } isExpected)
        {
            found.Add(new StepComment(line, isExpected, text.ToString()));
        }
    }

    private static GherkinStep ToStep(GherkinDialect dialect, GherkinAst.Step step) =>
        new(
            KeywordOf(dialect, step.Keyword),
            step.Text,
            null,
            null,
            step.DocString?.Content,
            step.DataTable is { } table ? CellsOf(table) : null);

    private static List<IReadOnlyList<string>> CellsOf(GherkinAst.DataTable table) =>
        [.. table.Rows.Select(row => (IReadOnlyList<string>)[.. row.Cells.Select(cell => cell.Value)])];

    /// <summary>
    /// The keyword as this product spells it, or null. <c>*</c> is checked first and answers null, which is the whole reason this is a cascade rather
    /// than a lookup: the dialect lists <c>*</c> under EVERY keyword, so a membership test in any other order classifies a format-neutral step as
    /// Given. An unrecognised keyword is <c>CaseEdit</c>'s field error, not an exception here.
    /// </summary>
    private static string? KeywordOf(GherkinDialect dialect, string? raw)
    {
        var keyword = raw?.Trim() ?? string.Empty;
        if (keyword.Length == 0 || keyword == "*")
        {
            return null;
        }

        if (Matches(dialect.AndStepKeywords, keyword))
        {
            return "AND";
        }

        if (Matches(dialect.ButStepKeywords, keyword))
        {
            return "BUT";
        }

        if (Matches(dialect.GivenStepKeywords, keyword))
        {
            return "GIVEN";
        }

        if (Matches(dialect.WhenStepKeywords, keyword))
        {
            return "WHEN";
        }

        return Matches(dialect.ThenStepKeywords, keyword) ? "THEN" : null;
    }

    // =====================================================================
    // helpers
    // =====================================================================

    /// <summary>
    /// The text inside a nameless wrapper of its own dialect — a <c>Feature:</c>, and a <c>Scenario:</c> as well when the text does not already name
    /// one. Reached only for a text that produced no feature at all. The <c># language:</c> header moves to the top because it is only a header on
    /// line one.
    /// </summary>
    private static string Wrap(string source)
    {
        var language = LanguageOf(source);
        var dialect = DialectOf(language);

        var wrapped = new StringBuilder();
        if (language is not null)
        {
            wrapped.Append("# language: ").Append(language).Append('\n');
        }

        wrapped.Append(dialect.FeatureKeywords[0]).Append(":\n");
        if (!DeclaresScenario(dialect, source))
        {
            wrapped.Append("  ").Append(dialect.ScenarioKeywords[0]).Append(":\n");
        }

        foreach (var line in source.Split('\n').Where(line => !LanguageHeader().IsMatch(line)))
        {
            wrapped.Append(line).Append('\n');
        }

        return wrapped.ToString();
    }

    /// <summary>Whether the text opens a scenario of its own, read off the text because there is no AST: getting it wrong made a pasted <c>Scenario:</c> block refuse as "two scenarios".</summary>
    private static bool DeclaresScenario(GherkinDialect dialect, string source)
    {
        var openers = dialect.ScenarioKeywords.Concat(dialect.ScenarioOutlineKeywords).ToList();
        return source.Split('\n')
            .Select(line => line.Trim())
            .Any(stripped => openers.Any(opener => stripped.StartsWith(opener.Trim() + ":", StringComparison.Ordinal)));
    }

    private static string? LanguageOf(string source)
    {
        foreach (var line in source.Split('\n'))
        {
            var header = LanguageHeader().Match(line);
            if (header.Success)
            {
                return header.Groups[1].Value;
            }

            if (!string.IsNullOrWhiteSpace(line))
            {
                return null;
            }
        }

        return null;
    }

    private static GherkinDialect DialectOf(string? language)
    {
        try
        {
            return Dialects.GetDialect(language ?? "en", null);
        }
        catch (NoSuchLanguageException)
        {
            return Dialects.DefaultDialect;
        }
    }

    private static List<GherkinAst.Scenario> ScenariosOf(GherkinAst.Feature feature)
    {
        // A Rule is flattened rather than refused: a paste with a Rule around its single scenario is a paste with one scenario in it, and
        // reading it as none would answer "No steps found" about text that plainly has steps.
        var scenarios = new List<GherkinAst.Scenario>();
        foreach (var child in feature.Children)
        {
            switch (child)
            {
                case GherkinAst.Scenario scenario:
                    scenarios.Add(scenario);
                    break;
                case GherkinAst.Rule rule:
                    scenarios.AddRange(rule.Children.OfType<GherkinAst.Scenario>());
                    break;
            }
        }

        return scenarios;
    }

    private static List<GherkinAst.Background> BackgroundsOf(GherkinAst.Feature feature)
    {
        var backgrounds = new List<GherkinAst.Background>();
        foreach (var child in feature.Children)
        {
            switch (child)
            {
                case GherkinAst.Background background:
                    backgrounds.Add(background);
                    break;
                case GherkinAst.Rule rule:
                    backgrounds.AddRange(rule.Children.OfType<GherkinAst.Background>());
                    break;
            }
        }

        return backgrounds;
    }

    /// <summary>
    /// The refusal as <c>errors.text</c> carries it — <c>Line 4, column 3: …</c> — and its line. The library's own message opens with <c>(4:3):</c>,
    /// a spelling no end user reads, so it is stripped and recomposed. The line is read off the same location the sentence names, so the number
    /// beside the text and the number inside the sentence cannot disagree.
    /// </summary>
    private static GherkinSyntaxException Refuse(ParseFailure error)
    {
        var message = error.Message;
        var close = message.IndexOf("): ", StringComparison.Ordinal);
        if (message.StartsWith('(') && close > 0)
        {
            message = message[(close + "): ".Length)..];
        }

        var sentence = error.Location is { } at
            ? string.Create(CultureInfo.InvariantCulture, $"Line {at.Line}, column {at.Column}: {message}")
            : message;
        return new GherkinSyntaxException(GherkinRefusal.Syntax, sentence, error.Location?.Line);
    }

    /// <summary>A description block with its common leading whitespace removed: Gherkin keeps it as it sits in the file, indentation included.</summary>
    internal static string? Dedent(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var lines = description.Split('\n');
        var margin = lines
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line.Length - line.TrimStart().Length)
            .DefaultIfEmpty(0)
            .Min();
        return string.Join('\n', lines.Select(line => line.Length < margin ? line.Trim() : line[margin..])).Trim();
    }

    private static bool Matches(IEnumerable<string> keywords, string? keyword)
    {
        var trimmed = keyword?.Trim() ?? string.Empty;
        return keywords.Any(candidate => candidate.Trim() == trimmed);
    }

    private static string WithoutAt(string tag) => tag.StartsWith('@') ? tag[1..] : tag;

    private static string? BlankToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static void AddOnce(List<string> list, string value)
    {
        if (!list.Contains(value))
        {
            list.Add(value);
        }
    }
}
