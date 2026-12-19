using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting;

/// <summary>
/// The Java <c>ExecutionFactRefreshService</c>: project the company's recorded executions into <c>execution_fact</c>, then
/// re-derive <c>failing_repeatedly</c> and the flake evidence from it, in one transaction and in that order. An idempotent
/// recompute, so it is also the fact log's rebuild path.
/// </summary>
internal sealed partial class ExecutionFactRefreshService(
    ExecutionSource source,
    TcmsDbContext db,
    ICompanyContext company,
    AfterCommit afterCommit,
    IOptions<ReportingOptions> options,
    TimeProvider time,
    ILogger<ExecutionFactRefreshService> logger) : IExecutionFactRefresh
{
    public async Task<int> RefreshAsync(CancellationToken cancellationToken)
    {
        var companyId = company.CompanyId ?? throw new CompanyContextMissingException();
        var thresholds = options.Value;
        using var span = ReportingTelemetry.Source.StartActivity(ReportingTelemetry.FactsRefreshSpan);
        span?.SetTag(TelemetryAttributes.CompanyId, companyId);
        try
        {
            var now = time.GetUtcNow();
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            var facts = await source.ProjectRecordedExecutionsAsync(cancellationToken);
            var signals = await source.RecomputeFailingRepeatedlyAsync(thresholds.FailingRepeatedlyWindow, now, cancellationToken);
            var scored = await source.RecomputeFlakeScoresAsync(
                now - thresholds.FlakeWindow, thresholds.FlakeMinimumTransitions, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            await afterCommit.RunAsync(
                db,
                _ =>
                {
                    ReportingTelemetry.FactsProjected.Add(facts);
                    return Task.CompletedTask;
                },
                cancellationToken);
            LogRefreshed(facts, signals, scored);
            return facts;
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

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Projected {Facts} execution facts, re-derived failing_repeatedly for {Signals} cases and flake evidence for {Scored} cases")]
    private partial void LogRefreshed(int facts, int signals, int scored);
}
