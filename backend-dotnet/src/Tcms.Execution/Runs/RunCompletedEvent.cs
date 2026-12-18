using RunView = Tcms.Http.Contract.TestRun;

namespace Tcms.Execution.Runs;

/// <summary>
/// The <c>execution.run_completed</c> payload — the Java <c>RunCompletedEvent</c>. It is the whole notice: its consumer may not
/// read <c>test_run</c>. The member names are a wire format held by rows at rest.
/// </summary>
internal sealed record RunCompletedEvent(
    Guid EventId,
    Guid RunId,
    string RunKey,
    string RunName,
    Guid ProjectId,
    string Status,
    int Passed,
    int Failed,
    int Blocked,
    int Total)
{
    public const string Aggregate = "run";

    public static RunCompletedEvent Of(Guid eventId, Guid projectId, RunView run) =>
        new(
            eventId,
            run.Id,
            run.Key,
            run.Name,
            projectId,
            run.Status.ToString(),
            run.Counts.Passed,
            run.Counts.Failed,
            run.Counts.Blocked,
            run.Counts.Total);
}
