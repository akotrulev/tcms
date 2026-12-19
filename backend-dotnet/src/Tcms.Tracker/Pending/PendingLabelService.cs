using Tcms.Http.Contract;
using Tcms.Tracker.Boards;

namespace Tcms.Tracker.Pending;

/// <summary>Plan 030 Q2's stand-in until B4 ports the service.</summary>
internal sealed class PendingLabelService : ILabelService
{
    public Task<TrackerGate<LabelOutcome>> CreateAsync(Guid userId, Guid projectId, LabelInput input, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public Task<TrackerGate<LabelOutcome>> PutIssueLabelsAsync(
        Guid userId, string key, IssueLabelsInput input, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");
}
