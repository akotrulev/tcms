using Tcms.Http.Contract;

namespace Tcms.Reporting.Pending;

internal sealed class PendingReportReadService : IReportReadService
{
    public Task<ReportRead<ReportJob>> PollAsync(Guid userId, Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B7");
}
