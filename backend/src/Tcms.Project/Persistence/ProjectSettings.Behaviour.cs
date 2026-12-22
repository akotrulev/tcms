namespace Tcms.Project.Persistence;

/// <summary>
/// The Java <c>ProjectSettings</c>' factory and its one mutator. A project without a row reads as <see cref="Defaults"/>;
/// a write creates the row the first time.
/// </summary>
public sealed partial class ProjectSettings
{
    /// <summary>Time tracking is on by default (016 D-g); hours somebody worked are not a display setting.</summary>
    public const bool DefaultTrackTime = true;

    /// <summary>The largest part an area is split into until somebody chooses (plan 041); the column's own default.</summary>
    public const short DefaultReleaseAreaLimit = 9;

    /// <summary>The settings of a project that has no row: every review opt-in off, no peer minimum, approvals retained.</summary>
    public static ReviewSettings Defaults { get; } =
        new(false, false, false, false, 0, false, EditAfterApprovalMode.Retain, false, false);

    /// <param name="companyId">The open company, never a request value.</param>
    public static ProjectSettings Initial(Guid companyId, Guid projectId, DateTimeOffset now)
    {
        var created = new ProjectSettings
        {
            ProjectId = projectId,
            CompanyId = companyId,
            CreatedAt = now.UtcDateTime,
            EditAfterApproval = EditAfterApprovalMode.Retain,
            ReleaseAreaLimit = DefaultReleaseAreaLimit,
        };
        created.Apply(Defaults, DefaultTrackTime, null, now);
        return created;
    }

    /// <summary>Replaces every setting at once — the PUT is a whole document, as the Java's was.</summary>
    public void Apply(ReviewSettings settings, bool trackTime, Guid? actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ReviewEnabledCase = settings.ReviewEnabledCase;
        ReviewEnabledSuite = settings.ReviewEnabledSuite;
        ReviewEnabledPlan = settings.ReviewEnabledPlan;
        ReviewEnabledDoc = settings.ReviewEnabledDoc;
        RequiredPeerReviews = settings.RequiredPeerReviews;
        AuthorMayApproveOwnWork = settings.AuthorMayApproveOwnWork;
        EditAfterApproval = settings.EditAfterApproval;
        RequireApprovedCaseForRun = settings.RequireApprovedCaseForRun;
        ReviewEnabledIssue = settings.ReviewEnabledIssue;
        TrackTime = trackTime;
        UpdatedBy = actorId;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }

    /// <summary>Plan 041: null turns splitting off. Part of the write <see cref="Apply"/> makes, so it moves no version of its own.</summary>
    public void LimitAreas(short? limit) => ReleaseAreaLimit = limit;

    public ReviewSettings ToSettings() =>
        new(
            ReviewEnabledCase,
            ReviewEnabledSuite,
            ReviewEnabledPlan,
            ReviewEnabledDoc,
            RequiredPeerReviews,
            AuthorMayApproveOwnWork,
            EditAfterApproval,
            RequireApprovedCaseForRun,
            ReviewEnabledIssue);
}
