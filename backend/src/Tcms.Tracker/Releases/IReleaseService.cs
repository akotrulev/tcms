using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>The Java <c>ReleaseService</c>: a project's releases.</summary>
public interface IReleaseService
{
    /// <summary>
    /// The project's releases by stack position, then Open, Cut, Closed, newest first. A <paramref name="stackId"/> that is not this
    /// project's is unreachable.
    /// </summary>
    Task<TrackerGate<IReadOnlyList<ReleaseSummary>>> ListAsync(
        Guid userId, Guid projectId, Guid? stackId, ReleaseStatus? status, CancellationToken cancellationToken);

    Task<TrackerGate<Release>> GetAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken);

    /// <param name="patch">Which members of <paramref name="request"/> the caller sent.</param>
    Task<TrackerGate<ReleaseOutcome>> UpdateAsync(
        Guid userId, Guid releaseId, ReleaseUpdate request, PatchBody patch, CancellationToken cancellationToken);
}

/// <summary>The Java <c>ReleaseService.Outcome</c>.</summary>
public abstract record ReleaseOutcome
{
    private ReleaseOutcome()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ReleaseOutcome;

    public sealed record Duplicate(string Version) : ReleaseOutcome;

    /// <summary>The release is cut or closed and the edit asked for its version or target date.</summary>
    public sealed record Frozen(string Detail) : ReleaseOutcome;

    public sealed record Written(Release View) : ReleaseOutcome;

    /// <summary>Another writer moved the release's <c>lock_version</c> first.</summary>
    public sealed record Stale : ReleaseOutcome;
}
