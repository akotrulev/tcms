namespace Tcms.Reporting.Pending;

internal sealed class PendingCoverageMatrixReport : ICoverageMatrixReport
{
    public string Type => throw new NotImplementedException("B4");

    public string Description => throw new NotImplementedException("B4");

    public Task<ReportModel> ComputeAsync(Guid projectId, ReportParameters parameters, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");
}
