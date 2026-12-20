using Tcms.Http.Contract;

namespace Tcms.Execution.Ingestion;

/// <summary>What a matched report comes to before anything is written — the Java <c>IngestionService</c>'s pure half.</summary>
internal static class IngestionRules
{
    private const string UnnamedRun = "Ingested results";

    /// <summary>
    /// One entry per matched case, holding the most severe of the tests that matched it, in the order the report first names
    /// the cases.
    /// </summary>
    public static IReadOnlyList<CaseMatch> WorstPerCase(IReadOnlyList<CaseMatch> matches) =>
    [
        .. matches.Where(match => match.CaseId is not null)
            .GroupBy(match => match.CaseId)
            .Select(group => group.MaxBy(match => match.Result.Outcome.Severity())!),
    ];

    /// <summary>
    /// Every test that produced no result, in report order: placed nowhere, or on a case the named run does not hold.
    /// </summary>
    public static IReadOnlyList<UnmatchedTest> UnmatchedIn(IReadOnlyList<CaseMatch> matches, IReadOnlySet<Guid> recorded) =>
    [
        .. matches.Where(match => match.CaseId is not { } caseId || !recorded.Contains(caseId))
            .Select(match => new UnmatchedTest(match.Result.FullName, match.Result.NormalizedName, match.Result.Outcome)),
    ];

    /// <summary>
    /// The refusal when the project has no status of a kind the report's matched tests need, else null. Refused rather than
    /// substituted: a skip recorded as a failure is a verdict no runner reported.
    /// </summary>
    public static string? MissingKinds(IReadOnlyList<CaseMatch> matches, IReadOnlyCollection<StatusKind> held)
    {
        var absent = matches.Where(match => match.CaseId is not null)
            .Select(match => match.Result.Outcome.Kind())
            .Where(kind => !held.Contains(kind))
            .Select(kind => kind.ToString())
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToList();
        return absent.Count == 0
            ? null
            : $"This project has no result status of kind {string.Join(", ", absent)}, so those results have nowhere to go. "
                + "Add one in the project's result statuses.";
    }

    /// <summary>The caller's name, else the build's, which is what somebody searches for.</summary>
    public static string RunName(string? runName, string? buildNumber)
    {
        if (!string.IsNullOrWhiteSpace(runName))
        {
            return runName;
        }

        return string.IsNullOrWhiteSpace(buildNumber) ? UnnamedRun : "CI " + buildNumber;
    }

    /// <summary>
    /// The run's own idempotency key. Prefixed, so a job using one key for a run it made by hand and for its report does not
    /// replay the run.
    /// </summary>
    public static string RunKey(string idempotencyKey) => "ingest:" + idempotencyKey;
}
