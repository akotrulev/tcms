namespace Tcms.Project;

/// <summary>
/// <c>PUT /projects/{projectId}/settings</c>'s body, every member nullable: the contract's <c>ProjectSettingsUpdate</c> binds
/// a missing peer count as zero and an unknown <c>editAfterApproval</c> as a framework 400, where the Java files each as a
/// field error and reads the mode without case.
/// </summary>
internal sealed record ProjectSettingsBody(
    bool? ReviewEnabledCase,
    bool? ReviewEnabledSuite,
    bool? ReviewEnabledPlan,
    bool? ReviewEnabledDoc,
    int? RequiredPeerReviews,
    bool? AuthorMayApproveOwnWork,
    string? EditAfterApproval,
    bool? RequireApprovedCaseForRun,
    bool? ReviewEnabledIssue,
    bool? TrackTime);
