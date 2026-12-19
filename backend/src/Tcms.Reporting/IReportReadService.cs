using Tcms.Http.Contract;

namespace Tcms.Reporting;

/// <summary>Reading report jobs and what they produced: the Java <c>ReportReadService</c>. Plan 031 B7 implements it.</summary>
/// <remarks>The caller has set the company and opened no transaction: the call is its own unit of work.</remarks>
public interface IReportReadService
{
    /// <summary>One job of the project, as the poll serves it.</summary>
    Task<ReportRead<ReportJob>> PollAsync(Guid userId, Guid projectId, Guid jobId, CancellationToken cancellationToken);
}
