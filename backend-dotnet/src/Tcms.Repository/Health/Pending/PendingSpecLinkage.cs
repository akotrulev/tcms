namespace Tcms.Repository.Health.Pending;

/// <summary>Plan 027 Q7's stand-in for B8's <c>SpecLinkage</c>.</summary>
internal sealed class PendingSpecLinkage : ISpecLinkage
{
    public Task<int> RecomputeLinkageSignalsAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B8");
}
