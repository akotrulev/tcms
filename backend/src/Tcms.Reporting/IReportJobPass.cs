namespace Tcms.Reporting;

/// <summary>One pass of the report worker over every company. <see cref="ReportJobWorker"/> decides when.</summary>
internal interface IReportJobPass
{
    Task RunAsync(CancellationToken cancellationToken);
}
