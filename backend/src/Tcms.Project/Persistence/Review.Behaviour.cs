namespace Tcms.Project.Persistence;

/// <summary>
/// The Java <c>Review</c>'s factory and its two endings. A review is opened by a ladder, pinned to the version submitted,
/// and closed by a ladder; nothing else moves its state.
/// </summary>
public sealed partial class Review
{
    public ReviewSubjectType Subject => ReviewSubjectTypes.FromColumn(SubjectType);

    public bool IsOpen => State == ReviewStates.InReview;

    /// <param name="requiredPeerReviews">The project's minimum at submission, pinned here: raising the bar later governs
    /// reviews opened afterwards, never one whose reviewers were already asked.</param>
    /// <param name="submittedBy">The authenticated caller who moved the artifact into review.</param>
    public static Review Open(
        Guid id,
        Guid companyId,
        Guid projectId,
        ReviewSubjectType subjectType,
        Guid subjectId,
        int subjectVersionNo,
        int requiredPeerReviews,
        Guid? submittedBy,
        DateTimeOffset at) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            SubjectType = ReviewSubjectTypes.ColumnOf(subjectType),
            SubjectId = subjectId,
            SubjectVersionNo = subjectVersionNo,
            State = ReviewStates.InReview,
            RequiredPeerReviews = requiredPeerReviews,
            CreatedAt = at.UtcDateTime,
            CreatedBy = submittedBy,
        };

    public void Approve(Guid? approver, DateTimeOffset at)
    {
        State = ReviewStates.Approved;
        ApprovedBy = approver;
        ApprovedAt = at.UtcDateTime;
        LockVersion++;
    }

    /// <summary>Ends the review without a sign-off: a withdrawal when its submitter takes it back, a rejection otherwise.</summary>
    public void Close(bool withdrawn)
    {
        State = withdrawn ? ReviewStates.Withdrawn : ReviewStates.Rejected;
        LockVersion++;
    }
}
