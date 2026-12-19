namespace Tcms.Reporting;

/// <summary>
/// Refreshes <c>suite_run_summary</c> and <c>plan_snapshot</c> for the scope's company: the Java
/// <c>RollupRefreshService</c>.
/// </summary>
public interface IRollupRefresh
{
    /// <summary>
    /// One refresh of both rollups in a transaction of its own; the rows written, corrected or deleted. A scope with no
    /// company is refused with <c>CompanyContextMissingException</c>.
    /// </summary>
    Task<int> RefreshAsync(CancellationToken cancellationToken);
}
