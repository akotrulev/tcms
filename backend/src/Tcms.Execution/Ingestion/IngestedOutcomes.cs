using Tcms.Http.Contract;

namespace Tcms.Execution.Ingestion;

internal static class IngestedOutcomes
{
    /// <summary>The kind of result status an outcome records as. A throw and a failed assertion are both a failure.</summary>
    public static StatusKind Kind(this IngestedOutcome outcome) => outcome switch
    {
        IngestedOutcome.PASSED => StatusKind.PASSED,
        IngestedOutcome.FAILED or IngestedOutcome.ERRORED => StatusKind.FAILED,
        IngestedOutcome.SKIPPED => StatusKind.SKIPPED,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Not an ingested outcome."),
    };

    /// <summary>
    /// How bad an outcome is, where several reduce to one: a scenario's steps, and the tests that matched one case.
    /// </summary>
    public static int Severity(this IngestedOutcome outcome) => outcome switch
    {
        IngestedOutcome.FAILED => 3,
        IngestedOutcome.ERRORED => 2,
        IngestedOutcome.SKIPPED => 1,
        IngestedOutcome.PASSED => 0,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Not an ingested outcome."),
    };
}
