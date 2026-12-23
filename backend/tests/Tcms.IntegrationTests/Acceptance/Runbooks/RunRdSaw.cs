namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// One result to report: the runbook test (by the name the class holds it under), how it came out, what was looked at, what was seen and the
/// name of a file to send with it.
/// </summary>
public sealed record RunRdSaw(string Test, string Outcome, string? Surface, string Observed, string? File = null)
{
    public static RunRdSaw Passed(string test, string? seen = null) => Of(test, "PASSED", "SCREEN", seen);

    public static RunRdSaw PassedApi(string test, string? seen = null) => Of(test, "PASSED", "API_ONLY", seen);

    public static RunRdSaw Failed(string test, string? seen = null) => Of(test, "FAILED", "SCREEN", seen);

    /// <summary>Not run, with why: no surface.</summary>
    public static RunRdSaw NotRun(string test, string why) => new(test, "NOT_RUN", null, why);

    private static RunRdSaw Of(string test, string outcome, string surface, string? seen) =>
        new(test, outcome, surface, seen ?? $"seen {test}");
}
