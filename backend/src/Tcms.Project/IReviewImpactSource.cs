using Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>
/// What a module outside <c>project</c> contributes to <c>GET /projects/{projectId}/settings/review-impact</c> — the Java
/// <c>ReviewImpactSource</c>, implemented by documentation (029, draft pages) and execution (028, plans a gate would block).
/// Resolved as <c>IEnumerable&lt;IReviewImpactSource&gt;</c>; none is registered until those plans land, and none means
/// zero and an empty list.
/// </summary>
public interface IReviewImpactSource
{
    /// <summary>Documentation pages of <paramref name="projectId"/> still in DRAFT.</summary>
    Task<int> DraftDocPagesAsync(Guid projectId, CancellationToken cancellationToken);

    /// <summary>The plans of <paramref name="projectId"/> that <paramref name="settings"/>' gating rules stop from running.</summary>
    Task<IReadOnlyList<PlansBlockedFromRunning>> PlansBlockedFromRunningAsync(
        Guid projectId, ReviewSettings settings, CancellationToken cancellationToken);
}
