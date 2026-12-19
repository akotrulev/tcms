namespace Tcms.Repository.Features;

/// <summary>
/// One step as Gherkin text spells it and a case stores it: the shape the parser produces, the renderer consumes and an import writes from.
/// <c>Keyword</c> is the contract's wire name (<c>GIVEN</c>, …) or null for <c>*</c>, a string rather than the enum so a step a caller sends
/// with a keyword this product does not know reaches <c>CaseEdit</c>'s field error instead of failing to bind.
/// </summary>
internal sealed record GherkinStep(
    string? Keyword,
    string Action,
    string? TestData,
    string? ExpectedResult,
    string? DocString,
    IReadOnlyList<IReadOnlyList<string>>? DataTable);

/// <summary>One <c>Background:</c> step: its first line, and every line of it (the step itself, then its block argument).</summary>
internal sealed record BackgroundStep(string Title, IReadOnlyList<string> Body);

/// <summary>A pasted scenario read as the fields the editor holds (the Java <c>GherkinParseResult</c>).</summary>
internal sealed record GherkinParsed(
    string? Title,
    string? Objective,
    IReadOnlyList<string> Tags,
    IReadOnlyList<BackgroundStep> Background,
    IReadOnlyList<GherkinStep> Steps);

/// <summary>A whole <c>.feature</c> file as the import reads it: its name, and every scenario with a refusal as data (the Java <c>ParsedFeature</c>).</summary>
internal sealed record ParsedFeature(string? Name, IReadOnlyList<ParsedScenario> Scenarios);

/// <param name="Line">1-based line of the <c>Scenario:</c> keyword.</param>
/// <param name="Source">The scenario's own text, cut from the file: what the next import compares against.</param>
/// <param name="Refusal">Why this one scenario cannot be imported, or null. A refused scenario carries no steps.</param>
internal sealed record ParsedScenario(
    string? Name,
    int Line,
    string? Objective,
    IReadOnlyList<string> Tags,
    IReadOnlyList<BackgroundStep> Background,
    IReadOnlyList<GherkinStep> Steps,
    string Source,
    string? Refusal);
