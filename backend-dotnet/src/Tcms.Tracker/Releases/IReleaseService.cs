using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>The Java <c>ReleaseService</c>: a project's releases.</summary>
public interface IReleaseService
{
    /// <summary>The project's releases in release-key order.</summary>
    Task<TrackerGate<IReadOnlyList<ReleaseSummary>>> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken);

    Task<TrackerGate<Release>> GetAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken);

    Task<TrackerGate<ReleaseOutcome>> CreateAsync(
        Guid userId, Guid projectId, ReleaseInput input, CancellationToken cancellationToken);

    /// <param name="patch">Which members of <paramref name="request"/> the caller sent.</param>
    Task<TrackerGate<ReleaseOutcome>> UpdateAsync(
        Guid userId, Guid releaseId, ReleaseUpdate request, PatchBody patch, CancellationToken cancellationToken);

    Task<TrackerGate<ReleaseOutcome>> DeleteAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken);

    Task<TrackerGate<ReleaseOutcome>> PublishAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken);
}

/// <summary>The Java <c>ReleaseService.Outcome</c>.</summary>
public abstract record ReleaseOutcome
{
    private ReleaseOutcome()
    {
    }

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ReleaseOutcome;

    public sealed record Duplicate(string Version) : ReleaseOutcome;

    public sealed record Written(Release View) : ReleaseOutcome;

    public sealed record Deleted : ReleaseOutcome;

    /// <summary>Another writer moved the release's <c>lock_version</c> first.</summary>
    public sealed record Stale : ReleaseOutcome;
}
