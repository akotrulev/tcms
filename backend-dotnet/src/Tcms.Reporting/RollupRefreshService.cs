using Microsoft.Extensions.Logging;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting;

/// <summary>
/// The Java <c>RollupRefreshService</c>: new suite summaries, then their counts, then the plan snapshot and its prune, in one
/// transaction and in that order.
/// </summary>
internal sealed partial class RollupRefreshService(
    ExecutionSource source,
    TcmsDbContext db,
    ICompanyContext company,
    AfterCommit afterCommit,
    ILogger<RollupRefreshService> logger) : IRollupRefresh
{
    public async Task<int> RefreshAsync(CancellationToken cancellationToken)
    {
        var companyId = company.CompanyId ?? throw new CompanyContextMissingException();
        using var span = ReportingTelemetry.Source.StartActivity(ReportingTelemetry.RollupsRefreshSpan);
        span?.SetTag(TelemetryAttributes.CompanyId, companyId);
        try
        {
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            var suitesInserted = await source.InsertNewSuiteRunSummariesAsync(cancellationToken);
            var suitesCorrected = await source.CorrectSuiteRunCountsAsync(cancellationToken);
            var planRows = await source.RefreshPlanSnapshotAsync(cancellationToken);
            var planPruned = await source.PrunePlanSnapshotAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            await afterCommit.RunAsync(
                db,
                _ =>
                {
                    Count("suite_run_summary", suitesInserted + suitesCorrected);
                    Count("plan_snapshot", planRows + planPruned);
                    return Task.CompletedTask;
                },
                cancellationToken);
            LogRefreshed(suitesInserted, suitesCorrected, planRows, planPruned);
            return suitesInserted + suitesCorrected + planRows + planPruned;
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

    private static void Count(string table, int rows) =>
        ReportingTelemetry.RollupRowsWritten.Add(rows, new KeyValuePair<string, object?>(ReportingTelemetry.TableTag, table));

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Rollups refreshed: suite +{SuitesInserted} ~{SuitesCorrected}, plan ~{PlanRows} -{PlanPruned}")]
    private partial void LogRefreshed(int suitesInserted, int suitesCorrected, int planRows, int planPruned);
}
