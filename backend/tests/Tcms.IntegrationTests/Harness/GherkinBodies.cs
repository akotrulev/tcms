namespace Tcms.IntegrationTests.Harness;

/// <summary>The unsaved case the editor posts to <c>render-gherkin</c> (plan 027 Q5): the members the Java tests wrote, in their order.</summary>
public static class GherkinBodies
{
    /// <summary>A Gherkin case called <paramref name="title"/> with <paramref name="steps"/>, filed in <paramref name="suiteId"/> when there is one.</summary>
    public static CaseBody Draft(string title, Guid? suiteId, IEnumerable<CaseBody> steps)
    {
        var body = new CaseBody().With("title", title);
        if (suiteId is not null)
        {
            body.With("suiteId", suiteId.Value.ToString("D"));
        }

        return body
            .With("stepFormat", "GHERKIN")
            .With("priority", "MEDIUM")
            .With("automationStatus", "MANUAL")
            .With("steps", steps);
    }

    /// <summary>A step of <paramref name="keyword"/> and <paramref name="action"/> and nothing else.</summary>
    public static CaseBody Step(string keyword, string action) => new CaseBody().With("keyword", keyword).With("action", action);

    /// <summary>The same with the expected result the step's <c># expected:</c> comment carries.</summary>
    public static CaseBody Step(string keyword, string action, string expectedResult) => Step(keyword, action).With("expectedResult", expectedResult);
}
