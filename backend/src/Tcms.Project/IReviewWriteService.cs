using ReviewView = Tcms.Http.Contract.Review;

namespace Tcms.Project;

/// <summary>A subject's reviews and the peers' writes on an open one. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IReviewWriteService
{
    Task<IReadOnlyList<ReviewView>?> FindForSubjectAsync(
        Guid userId, Guid projectId, ReviewSubjectType subjectType, Guid subjectId, CancellationToken cancellationToken);

    Task<ReviewWrite> RecordAsync(
        Guid userId, Guid projectId, Guid reviewId, ReviewParticipationBody? body, CancellationToken cancellationToken);

    Task<ReviewWrite> CommentAsync(
        Guid userId, Guid projectId, Guid reviewId, ReviewCommentBody? body, CancellationToken cancellationToken);

    Task<ReviewWrite> AssignAsync(
        Guid userId, Guid projectId, Guid reviewId, ReviewAssignmentBody? body, CancellationToken cancellationToken);
}
