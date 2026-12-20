using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Health;

/// <summary>
/// Re-derives every health signal this module can see for the company in context — the Java <c>CaseHealthRecomputeService</c>: execution, automation drift,
/// stale approval, condition drift, the documentation mirror, spec linkage, owner standing and completeness, in that order, in one transaction. The order is
/// load-bearing in one place: the mirror is rewritten before <see cref="ISpecLinkage"/> reads it. <c>FAILING_REPEATEDLY</c>, the eleventh signal, is another module's job.
/// </summary>
/// <remarks>
/// The transaction is <see cref="WriteTransaction"/>'s: begun here when none is open (the job and the two handlers open none), joined when a caller has
/// one — so a caller's rollback takes the recompute with it and EF is never asked to nest.
/// </remarks>
internal sealed partial class CaseHealthRecomputeService(
    TcmsDbContext db,
    ICompanyContext company,
    IExecutionFacts execution,
    IApprovalFacts approval,
    IConditionDrift conditionDrift,
    DocumentationFacts documentation,
    ISpecLinkage linkage,
    IOwnerStanding owners,
    ICaseCompleteness completeness,
    IOptions<CaseHealthOptions> options,
    TimeProvider time,
    ILogger<CaseHealthRecomputeService> logger) : ICaseHealthRecompute
{
    public async Task<int> RecomputeAsync(HealthTrigger trigger, CancellationToken cancellationToken)
    {
        var companyId = company.CompanyId ?? throw new CompanyContextMissingException();
        var thresholds = options.Value;
        var started = time.GetTimestamp();
        using var span = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.HealthRecomputeSpan);
        span?.SetTag(TelemetryAttributes.CompanyId, companyId);
        span?.SetTag(RepositoryTelemetry.Trigger, trigger.Tag());
        try
        {
            var now = time.GetUtcNow();
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            var cases = await execution.RecomputeExecutionSignalsAsync(now - thresholds.LongUnexecuted, now, cancellationToken);
            await execution.RecomputeAutomationDriftAsync(now - thresholds.StaleAutomation, now, cancellationToken);
            await approval.RecomputeStaleApprovalAsync(now, cancellationToken);
            await conditionDrift.RecomputeConditionDriftAsync(now, cancellationToken);
            var links = await documentation.RefreshCaseDocLinksAsync(cancellationToken);
            await linkage.RecomputeLinkageSignalsAsync(now, cancellationToken);
            await owners.RecomputeOrphanedAsync(now, cancellationToken);
            await completeness.RecomputeIncompleteAsync(now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            span?.SetTag(RepositoryTelemetry.Cases, cases);
            RepositoryTelemetry.HealthRecomputes.Add(1, new KeyValuePair<string, object?>(RepositoryTelemetry.Trigger, trigger.Tag()));
            RepositoryTelemetry.HealthRecomputeDuration.Record(
                time.GetElapsedTime(started).TotalSeconds, new KeyValuePair<string, object?>(RepositoryTelemetry.Trigger, trigger.Tag()));
            LogRecomputed(cases, links);
            return cases;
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
        Message = "Recomputed execution, automation-drift, approval, condition-drift, documentation-linkage, owner-standing and completeness health signals for {Cases} cases, and mirrored {Links} documentation links")]
    private partial void LogRecomputed(int cases, int links);
}
