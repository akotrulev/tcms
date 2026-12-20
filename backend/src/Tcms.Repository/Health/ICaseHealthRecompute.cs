namespace Tcms.Repository.Health;

/// <summary>
/// The whole-company case-health recompute — the Java <c>CaseHealthRecomputeService</c>: every fact source in one unit of work under the
/// scope's company, then the signals and the stamp of when they were derived. Declared in plan 027 Q7 so the recompute's tests could be written
/// before the code; <see cref="CaseHealthRecomputeService"/> implements it.
/// </summary>
public interface ICaseHealthRecompute
{
    /// <summary>
    /// Derives the signals of every live case of the scope's company in a transaction of its own (joining the caller's, if one is open);
    /// the number of cases written. <paramref name="trigger"/> is what asked, for the span and the metric.
    /// </summary>
    Task<int> RecomputeAsync(HealthTrigger trigger, CancellationToken cancellationToken);
}

public static class CaseHealthRecomputeExtensions
{
    /// <summary>A recompute nothing in particular asked for runs as the schedule would run it.</summary>
    public static Task<int> RecomputeAsync(this ICaseHealthRecompute recompute, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recompute);
        return recompute.RecomputeAsync(HealthTrigger.Schedule, cancellationToken);
    }
}
