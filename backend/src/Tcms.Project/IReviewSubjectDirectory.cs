namespace Tcms.Project;

/// <summary>
/// Names a review's subject for whoever reports on the review — the Java <c>ReviewSubjectDirectory</c>, a port
/// <c>Tcms.Project</c> declares and the subject's own module implements (plan 026 §3). Resolved as
/// <c>IEnumerable&lt;IReviewSubjectDirectory&gt;</c>, one per <see cref="ReviewSubjectType"/>; none is registered until
/// plans 027–029 port the implementers.
/// </summary>
public interface IReviewSubjectDirectory
{
    /// <summary>The one subject type this directory answers for.</summary>
    ReviewSubjectType SubjectType { get; }

    /// <summary>
    /// The subject <paramref name="subjectId"/> of <paramref name="projectId"/> in the active company, or <c>null</c> when
    /// it does not resolve: a review is history and outlives its subject, so "no such artifact" is an answer, not a fault.
    /// </summary>
    Task<ReviewSubject?> DescribeAsync(Guid projectId, Guid subjectId, CancellationToken cancellationToken);
}
