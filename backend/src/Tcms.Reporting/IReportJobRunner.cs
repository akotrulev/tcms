namespace Tcms.Reporting;

/// <summary>One tick of the report worker for one company: the Java <c>ReportJobRunner</c>. Plan 031 B7 implements it.</summary>
/// <remarks>The caller has set the company and opened no transaction. A scope with no company is refused.</remarks>
public interface IReportJobRunner
{
    /// <summary>Fails the abandoned claims, then generates the pending jobs; answers how many jobs the tick handled.</summary>
    Task<int> RunPendingJobsAsync(CancellationToken cancellationToken);
}
