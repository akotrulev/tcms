namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// One result to report: the runbook test (by the name the shop holds it under), how it came out, what was looked at and what was seen.
/// What was seen is <c>seen Tn</c> unless given.
/// </summary>
public sealed record RunFinSaw(string Test, string Outcome, string? Surface, string Observed)
{
    public static RunFinSaw Passed(string test, string? seen = null) => Of(test, "PASSED", "SCREEN", seen);

    public static RunFinSaw PassedApi(string test, string? seen = null) => Of(test, "PASSED", "API_ONLY", seen);

    public static RunFinSaw Failed(string test, string? seen = null) => Of(test, "FAILED", "SCREEN", seen);

    public static RunFinSaw FailedApi(string test, string? seen = null) => Of(test, "FAILED", "API_ONLY", seen);

    /// <summary>Not run, with why: no surface.</summary>
    public static RunFinSaw NotRun(string test, string why) => new(test, "NOT_RUN", null, why);

    private static RunFinSaw Of(string test, string outcome, string surface, string? seen) =>
        new(test, outcome, surface, seen ?? $"seen {test}");
}
