namespace Tcms.Execution.Persistence;

/// <summary><c>test_run.status</c>. Completed and aborted are the two ways a run is over.</summary>
internal static class RunStatus
{
    public const string NotStarted = "NOT_STARTED";
    public const string InProgress = "IN_PROGRESS";
    public const string Completed = "COMPLETED";
    public const string Aborted = "ABORTED";
}
