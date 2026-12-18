using Tcms.Http.Contract;

namespace Tcms.Execution.Pending;

/// <summary>Plan 028 Q4's stand-in until plan 028 B7 ports <c>SuiteHistoryService</c>.</summary>
internal sealed class PendingSuiteHistory : ISuiteHistory
{
    public Task<SuiteHistoryResponse?> HistoryAsync(Guid userId, Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B7");
}
