using Microsoft.Extensions.DependencyInjection;
using Tcms.Repository.Health;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Drives the case-health recompute the way its two callers do (plan 027 Q7): each call is one DI scope of <paramref name="host"/> set to one company — the
/// .NET company context (plan 025 §5) — and the services are the ones <c>Tcms.Repository.Health</c> declares, <c>Pending*</c> until B8.
/// The Java test opened <c>CompanyContext</c> and called the service; the scope is that.
/// </summary>
/// <remarks>
/// The whole recompute opens no transaction here: it is the service's own unit of work (Java's <c>@Transactional</c> on <c>recompute()</c>). A single
/// fact statement is run inside a transaction of this flow's, as the Java test's <c>inTransaction</c> did — a statement run outside one sees no company
/// and writes nothing, which would make every "leaves the other columns alone" assertion pass.
/// </remarks>
public sealed class CaseHealthFlow(TcmsAppFactory host)
{
    /// <summary>The fact statements the recompute is made of, by the name the Java test's <c>Statement</c> records give them.</summary>
    public static IReadOnlyList<CaseHealthStatement> Statements { get; } =
    [
        new("ExecutionFacts.recomputeExecutionSignals", ["never_executed", "long_unexecuted"]),
        new("ExecutionFacts.recomputeAutomationDrift", ["stale_automation", "undeclared_automation"]),
        new("ApprovalFacts.recomputeStaleApproval", ["stale_approval"]),
        new("ConditionDrift.recomputeConditionDrift", ["condition_drift"]),
        new("SpecLinkage.recomputeLinkageSignals", ["outdated_spec_changed", "unlinked"]),
        new("OwnerStanding.recomputeOrphaned", ["orphaned"]),
        new("CaseCompleteness.recomputeIncomplete", ["incomplete"]),
    ];

    /// <summary>One whole recompute of <paramref name="companyId"/>; the cases written.</summary>
    public async Task<int> RecomputeAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var scope = Enter(companyId);
        return await scope.ServiceProvider.GetRequiredService<ICaseHealthRecompute>().RecomputeAsync(cancellationToken);
    }

    /// <summary>One fact statement on its own, in a transaction, with the thresholds and the clock the service would give it.</summary>
    public async Task RunAsync(Guid companyId, CaseHealthStatement statement, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(statement);
        await using var scope = Enter(companyId);
        var services = scope.ServiceProvider;
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var thresholds = CaseHealthBinding.Thresholds(services);
        var db = services.GetRequiredService<TcmsDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        _ = statement.Name switch
        {
            "ExecutionFacts.recomputeExecutionSignals" =>
                await services.GetRequiredService<IExecutionFacts>().RecomputeExecutionSignalsAsync(now - thresholds.LongUnexecuted, now, cancellationToken),
            "ExecutionFacts.recomputeAutomationDrift" =>
                await services.GetRequiredService<IExecutionFacts>().RecomputeAutomationDriftAsync(now - thresholds.StaleAutomation, now, cancellationToken),
            "ApprovalFacts.recomputeStaleApproval" => await services.GetRequiredService<IApprovalFacts>().RecomputeStaleApprovalAsync(now, cancellationToken),
            "ConditionDrift.recomputeConditionDrift" => await services.GetRequiredService<IConditionDrift>().RecomputeConditionDriftAsync(now, cancellationToken),
            "SpecLinkage.recomputeLinkageSignals" => await services.GetRequiredService<ISpecLinkage>().RecomputeLinkageSignalsAsync(now, cancellationToken),
            "OwnerStanding.recomputeOrphaned" => await services.GetRequiredService<IOwnerStanding>().RecomputeOrphanedAsync(now, cancellationToken),
            "CaseCompleteness.recomputeIncomplete" => await services.GetRequiredService<ICaseCompleteness>().RecomputeIncompleteAsync(now, cancellationToken),
            _ => throw new ArgumentException($"{statement.Name} is no case-health statement.", nameof(statement)),
        };
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Records a coalesced <paramref name="eventType"/> in <paramref name="companyId"/> and commits, as a producer's unit of work does.</summary>
    public async Task RecordAsync(Guid companyId, string eventType, CancellationToken cancellationToken)
    {
        await using var scope = Enter(companyId);
        await scope.ServiceProvider.GetRequiredService<IOutbox>().RecordCoalescedAsync(eventType, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<TcmsDbContext>().SaveChangesAsync(cancellationToken);
    }

    /// <summary>One dispatcher pass over <paramref name="companyId"/>; the number of events delivered.</summary>
    public async Task<int> DispatchAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var scope = Enter(companyId);
        return await OutboxBinding.DispatchDueAsync(scope.ServiceProvider, cancellationToken);
    }

    private AsyncServiceScope Enter(Guid companyId)
    {
        var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        return scope;
    }
}

/// <summary>One fact statement of the recompute and the <c>case_health</c> columns it owns.</summary>
public sealed record CaseHealthStatement(string Name, IReadOnlyList<string> Owns);
