using Tcms.Project;

namespace Tcms.Tracker.Releases.Proof;

/// <summary>Declared ahead of its behaviour (plan 051 B1): the read is plan 051 B2's.</summary>
internal sealed class ReleaseProofs : IReleaseProofs
{
    public Task<IReadOnlyList<OpenReleaseProof>> ForOpenReleasesAsync(
        IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken) =>
        throw new NotImplementedException("IReleaseProofs is not implemented until plan 051 B2");
}
