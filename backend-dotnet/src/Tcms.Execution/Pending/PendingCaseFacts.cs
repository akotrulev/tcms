namespace Tcms.Execution.Pending;

/// <summary>Plan 028 Q4's stand-in until plan 028 B2 ports <c>CaseFacts</c>.</summary>
internal sealed class PendingCaseFacts : ICaseFacts
{
    public Task<IReadOnlyList<Guid>> CaseIdsInSuiteAsync(Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");
}
