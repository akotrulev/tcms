using Tcms.Http.Telemetry;

namespace Tcms.Reporting.Analytics;

/// <summary>The span each delivery analytic is computed under (plan 031 §4). A computation that fails marks it.</summary>
internal static class AnalyticsTrace
{
    public static async Task<TReport> RunAsync<TReport>(
        string spanName, Guid? companyId, Guid projectId, Func<Task<TReport>> compute, CancellationToken cancellationToken)
    {
        using var span = ReportingTelemetry.Source.StartActivity(spanName);
        span?.SetTag(TelemetryAttributes.CompanyId, companyId);
        span?.SetTag(TelemetryAttributes.ProjectId, projectId);
        try
        {
            return await compute();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            span.Failed(failure);
            throw;
        }
    }
}
