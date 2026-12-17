namespace Tcms.Repository.Health.Pending;

/// <summary>Plan 027 Q7's stand-in for B8's <c>CaseHealthRecomputeService</c>.</summary>
internal sealed class PendingCaseHealthRecompute : ICaseHealthRecompute
{
    public Task<int> RecomputeAsync(CancellationToken cancellationToken) =>
        throw new NotImplementedException("B8");
}
