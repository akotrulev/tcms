namespace Tcms.Repository.Health;

/// <summary>
/// The whole-company case-health recompute — the Java <c>CaseHealthRecomputeService</c>: every fact source in one unit of work under the
/// scope's company, then the signals and the stamp of when they were derived. Plan 027 Q7 declares it so the recompute's tests can be written
/// before the code; <see cref="Pending.PendingCaseHealthRecompute"/> stands in until B8.
/// </summary>
public interface ICaseHealthRecompute
{
    /// <summary>Derives the signals of every live case of the scope's company; the number of cases written.</summary>
    Task<int> RecomputeAsync(CancellationToken cancellationToken);
}
