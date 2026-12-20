namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The report request bodies (plan 031 Q3), written member by member (<see cref="CaseBody"/>): a generate request with no
/// <c>type</c> and one with a blank one are different requests.
/// </summary>
public static class ReportBodies
{
    public const string RunSummary = "run_summary";

    /// <summary>A generate request for <paramref name="type"/> over one run.</summary>
    public static CaseBody Generate(string type, string format, Guid runId) =>
        new CaseBody().With("type", type).With("format", format).With("parameters", RunParameters(runId));

    /// <summary>A generate request over a saved definition, which supplies the type and the base parameters.</summary>
    public static CaseBody Regenerate(Guid definitionId) =>
        new CaseBody().With("definitionId", definitionId.ToString("D")).With("format", "MD");

    /// <summary>A saved run summary of one run called <paramref name="name"/>.</summary>
    public static CaseBody Definition(string name, Guid runId) =>
        new CaseBody().With("type", RunSummary).With("name", name).With("parameters", RunParameters(runId));

    private static CaseBody RunParameters(Guid runId) => new CaseBody().With("runId", runId.ToString("D"));
}
