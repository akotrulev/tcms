namespace Tcms.Project;

/// <summary>
/// A project's review policy (plan §6g) — the Java <c>ReviewSettings</c>, read by the review and gating code of later
/// modules. <paramref name="EditAfterApproval"/> is an <see cref="EditAfterApprovalMode"/> value.
/// </summary>
public sealed record ReviewSettings(
    bool ReviewEnabledCase,
    bool ReviewEnabledSuite,
    bool ReviewEnabledPlan,
    bool ReviewEnabledDoc,
    int RequiredPeerReviews,
    bool AuthorMayApproveOwnWork,
    string EditAfterApproval,
    bool RequireApprovedCaseForRun,
    bool ReviewEnabledIssue)
{
    /// <summary>
    /// Whether a project reviews <paramref name="subjectType"/> at all (§6g's opt-in). Off, a ladder opens no review, so there
    /// is nobody to ask, nothing to judge and no precondition to meet.
    /// </summary>
    public bool ReviewEnabledFor(ReviewSubjectType subjectType) => subjectType switch
    {
        ReviewSubjectType.Case => ReviewEnabledCase,
        ReviewSubjectType.Suite => ReviewEnabledSuite,
        ReviewSubjectType.Plan => ReviewEnabledPlan,
        ReviewSubjectType.Doc => ReviewEnabledDoc,
        _ => throw new ArgumentOutOfRangeException(nameof(subjectType), subjectType, "Not a review subject type."),
    };
}
