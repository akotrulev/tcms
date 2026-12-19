using Microsoft.Extensions.DependencyInjection;
using Tcms.Reporting;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Where the rollup agreement meets <c>reporting</c>'s refresh, the Java <c>ExecutionFactRefreshService</c> and
/// <c>RollupRefreshService</c> (plan 028 D7, 025 D32). Neither type exists until plan 031, which binds these two bodies and removes
/// the <c>Awaits-031</c> category, editing no test file.
/// </summary>
public static class ReportingRollupBinding
{
    /// <summary>Refreshes <c>execution_fact</c> for the scope's company.</summary>
    public static Task RefreshFactsAsync(IServiceProvider scope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return scope.GetRequiredService<IExecutionFactRefresh>().RefreshAsync(cancellationToken);
    }

    /// <summary>Refreshes <c>plan_snapshot</c> and <c>suite_run_summary</c> for the scope's company.</summary>
    public static Task RefreshRollupsAsync(IServiceProvider scope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return scope.GetRequiredService<IRollupRefresh>().RefreshAsync(cancellationToken);
    }
}
