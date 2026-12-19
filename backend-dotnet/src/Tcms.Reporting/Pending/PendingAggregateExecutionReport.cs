using Tcms.Http.Contract;

namespace Tcms.Reporting.Pending;

internal sealed class PendingAggregateExecutionReport : IAggregateExecutionReport
{
    public string Type => throw new NotImplementedException("B3");

    public IReadOnlyList<StatusKind> WorstFirst => throw new NotImplementedException("B3");

    public Task<ReportModel> ComputeAsync(Guid projectId, ReportParameters parameters, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B3");
}
