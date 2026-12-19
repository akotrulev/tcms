using System.Diagnostics;
using Tcms.Http.Telemetry;

namespace Tcms.Reporting;

/// <summary>
/// The span and duration every report computation is run under (plan 031 §4). A computation that fails marks its span and
/// records no duration. A refusal is marked without its exception, whose sentence may quote a parameter value.
/// </summary>
internal static class ComputeTrace
{
    public static async Task<ReportModel> RunAsync(
        string reportType,
        Guid? companyId,
        Guid projectId,
        TimeProvider time,
        Func<Task<ReportModel>> compute,
        CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        using var span = ReportingTelemetry.Source.StartActivity(ReportingTelemetry.ComputeSpan);
        span?.SetTag(ReportingTelemetry.ReportTypeTag, reportType);
        span?.SetTag(TelemetryAttributes.CompanyId, companyId);
        span?.SetTag(TelemetryAttributes.ProjectId, projectId);
        try
        {
            var model = await compute();
            ReportingTelemetry.ComputeDuration.Record(
                time.GetElapsedTime(started).TotalSeconds,
                new KeyValuePair<string, object?>(ReportingTelemetry.ReportTypeTag, reportType));
            return model;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ArgumentException refusal) when (ReportRefusal.IsRefusal(refusal))
        {
            span?.SetStatus(ActivityStatusCode.Error, "refused");
            throw;
        }
        catch (Exception failure)
        {
            span.Failed(failure);
            throw;
        }
    }
}
