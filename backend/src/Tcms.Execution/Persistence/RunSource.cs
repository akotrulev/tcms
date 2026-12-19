namespace Tcms.Execution.Persistence;

/// <summary><c>test_run.source</c>: the door the run came through, never the caller's role.</summary>
internal static class RunSource
{
    public const string Manual = "MANUAL";
    public const string Ingested = "INGESTED";
    public const string Scheduled = "SCHEDULED";
}
