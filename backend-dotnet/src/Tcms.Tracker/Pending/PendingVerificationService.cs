using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B6 ports the service.</summary>
internal sealed class PendingVerificationService : IVerificationService
{
    public Task<TrackerGate<VerificationOutcome>> ReplaceAsync(
        Guid userId, string key, IssueTestCasesInput input, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B6");

    public Task<TrackerGate<IReadOnlyList<CaseVerification>>> VerificationsInAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B6");
}
