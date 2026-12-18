using Tcms.Http.Contract;

namespace Tcms.Execution;

/// <summary>
/// One suite's pass rate, run by run — the Java <c>SuiteHistoryService</c>. Declared in plan 028 Q4 so the rollup agreement could
/// be written before the code; plan 028 B7 implements it.
/// </summary>
public interface ISuiteHistory
{
    /// <summary>The suite's history as <paramref name="userId"/> reads it; null when the suite is not reachable.</summary>
    Task<SuiteHistoryResponse?> HistoryAsync(Guid userId, Guid projectId, Guid suiteId, CancellationToken cancellationToken);
}
