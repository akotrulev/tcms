namespace Tcms.Reporting;

/// <summary>
/// Brings <c>execution_fact</c>, and the two health signals read off it, up to date for the scope's company: the Java
/// <c>ExecutionFactRefreshService</c>. Plan 031 B2 implements it.
/// </summary>
public interface IExecutionFactRefresh
{
    /// <summary>
    /// One refresh in a transaction of its own; the fact rows inserted or corrected. A scope with no company (unset, or the
    /// instance scope) is refused with <c>CompanyContextMissingException</c> rather than refreshed as nothing.
    /// </summary>
    Task<int> RefreshAsync(CancellationToken cancellationToken);
}
