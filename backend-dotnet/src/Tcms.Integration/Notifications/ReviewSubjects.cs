using Tcms.Project;

namespace Tcms.Integration.Notifications;

/// <summary>The subject directories by type — the Java <c>ReviewSubjects</c>.</summary>
internal sealed class ReviewSubjects(IEnumerable<IReviewSubjectDirectory> directories)
{
    private readonly Dictionary<ReviewSubjectType, IReviewSubjectDirectory> byType =
        directories.ToDictionary(directory => directory.SubjectType);

    /// <summary>Null when the subject has since been deleted.</summary>
    /// <exception cref="InvalidOperationException">No module answers for the type.</exception>
    public Task<ReviewSubject?> DescribeAsync(
        ReviewSubjectType type, Guid projectId, Guid subjectId, CancellationToken cancellationToken) =>
        byType.TryGetValue(type, out var directory)
            ? directory.DescribeAsync(projectId, subjectId, cancellationToken)
            : throw new InvalidOperationException($"No IReviewSubjectDirectory is registered for {type}");
}
