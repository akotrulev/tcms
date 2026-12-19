using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>The Java <c>ReleaseService</c>: a project's releases.</summary>
public interface IReleaseService
{
    /// <summary>The project's releases in release-key order.</summary>
    Task<TrackerGate<IReadOnlyList<ReleaseSummary>>> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken);

    Task<TrackerGate<ReleaseOutcome>> CreateAsync(
        Guid userId, Guid projectId, ReleaseInput input, CancellationToken cancellationToken);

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
}
