using Tcms.Http.Contract;

namespace Tcms.Execution;

/// <summary>
/// One suite's pass rate, run by run — the Java <c>SuiteHistoryService</c>. An interface because the rollup
/// agreement reads it with no HTTP request.
/// </summary>
public interface ISuiteHistory
{
    /// <summary>The suite's history as <paramref name="userId"/> reads it; null when the suite is not reachable.</summary>
    Task<SuiteHistoryResponse?> HistoryAsync(Guid userId, Guid projectId, Guid suiteId, CancellationToken cancellationToken);
}
