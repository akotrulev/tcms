namespace Tcms.Reporting.Pending;

internal sealed class PendingExecutionSource : IExecutionSource
{
    public Task<IReadOnlyDictionary<Guid, CaseLabel>> CaseLabelsAsync(
        Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");

    public Task<IReadOnlyDictionary<Guid, int>> CaseVersionNumbersAsync(
        Guid projectId, IReadOnlyCollection<Guid> versionIds, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");

    public Task<IReadOnlyList<QuarantinedCase>> QuarantinedCasesAsync(Guid projectId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");
}
