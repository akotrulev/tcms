namespace Tcms.Repository.Features;

/// <summary>Why a paste was refused: the four <c>type</c> slugs a machine client tells apart (the Java <c>GherkinSyntaxException.Reason</c>).</summary>
internal enum GherkinRefusal
{
    Syntax,
    Outline,
    ManyScenarios,
    Empty,
}

/// <summary>
/// The only failure <see cref="GherkinScenarios"/> raises, and it carries the line the author has to look at. A text from a person that does not
/// parse is the ordinary case, so the endpoint turns this into a 400 and never lets it reach the 500 handler.
/// </summary>
internal sealed class GherkinSyntaxException : Exception
{
    public GherkinSyntaxException(GherkinRefusal reason, string message, int? line = null)
        : base(message)
    {
        Reason = reason;
        Line = line;
    }

    public GherkinRefusal Reason { get; }

    /// <summary>The 1-based line the refusal is about, or null when no line is the problem (an empty paste).</summary>
    public int? Line { get; }

    /// <summary>The <c>type</c> the refusal carries — the first refusals in this API with a type that is not <c>about:blank</c> (plan 025 D22).</summary>
    public string Type => Reason switch
    {
        GherkinRefusal.Syntax => "gherkin-syntax",
        GherkinRefusal.Outline => "gherkin-outline",
        GherkinRefusal.ManyScenarios => "gherkin-many-scenarios",
        GherkinRefusal.Empty => "gherkin-empty",
        _ => throw new InvalidOperationException($"Unmapped Gherkin refusal {Reason}."),
    };

    public string Title => Reason switch
    {
        GherkinRefusal.Syntax => "That is not valid Gherkin",
        GherkinRefusal.Outline => "Scenario Outline is not supported yet",
        GherkinRefusal.ManyScenarios => "More than one scenario",
        GherkinRefusal.Empty => "No steps found",
        _ => throw new InvalidOperationException($"Unmapped Gherkin refusal {Reason}."),
    };
}
