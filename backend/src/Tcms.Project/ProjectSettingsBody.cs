using System.Text.Json;

namespace Tcms.Project;

/// <summary>
/// <c>PUT /projects/{projectId}/settings</c>'s body, every member nullable: the contract's <c>ProjectSettingsUpdate</c> binds
/// a missing peer count as zero and an unknown <c>editAfterApproval</c> as a framework 400, where the Java files each as a
/// field error and reads the mode without case.
/// </summary>
/// <param name="ReleaseAreaLimit">
/// Plan 041: three answers, so not a nullable number. Absent keeps the stored limit, <c>null</c> turns splitting off, a number
/// sets it.
/// </param>
public sealed record ProjectSettingsBody(
    bool? ReviewEnabledCase,
    bool? ReviewEnabledSuite,
    bool? ReviewEnabledPlan,
    bool? ReviewEnabledDoc,
    int? RequiredPeerReviews,
    bool? AuthorMayApproveOwnWork,
    string? EditAfterApproval,
    bool? RequireApprovedCaseForRun,
    bool? ReviewEnabledIssue,
    bool? TrackTime,
    JsonElement ReleaseAreaLimit = default);
