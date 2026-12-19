namespace Tcms.Reporting;

/// <summary>One scheduled refresh across every company: <see cref="ExecutionFactJob"/>'s seam.</summary>
internal interface IExecutionFactPass
{
    Task RunAsync(CancellationToken cancellationToken);
}
