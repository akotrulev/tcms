namespace Tcms.Project.Persistence;

/// <summary>
/// <c>review.state</c> as stored — the Java <c>ReviewState</c>. Open while <see cref="InReview"/>; three ways to end, and a
/// withdrawal is not a rejection. The wire enum is <see cref="Http.Contract.ReviewState"/>.
/// </summary>
public static class ReviewStates
{
    public const string InReview = "IN_REVIEW";

    public const string Approved = "APPROVED";

    public const string Rejected = "REJECTED";

    public const string Withdrawn = "WITHDRAWN";
}
