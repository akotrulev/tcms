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
    bool ReviewEnabledIssue);
