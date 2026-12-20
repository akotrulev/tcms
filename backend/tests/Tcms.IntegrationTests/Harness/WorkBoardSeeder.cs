namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of the Java <c>work.BoardEndpointTest</c> (plan 030 Q3): two companies with identically keyed cases, so only ids
/// and company predicates scope the board. Every row exists to make one card appear or not appear.
/// </summary>
public sealed class WorkBoardSeeder(Seed seed, CancellationToken cancellationToken)
{
    public async Task<WorkBoardWorld> SeedAsync()
    {
        var company = await seed.TrackerCompanyAsync(cancellationToken);
        var umbra = await seed.TrackerCompanyAsync(cancellationToken);
        var project = await seed.TrackerProjectAsync(company, "BRDA", "Board Project", cancellationToken);
        var other = await seed.TrackerProjectAsync(company, "BRDB", "Sibling Project", cancellationToken);
        var second = await seed.TrackerProjectAsync(company, "BRDC", "Second Project", cancellationToken);
        var umbraProject = await seed.TrackerProjectAsync(umbra, "BRDU", "Umbra Project", cancellationToken);

        var lead = await seed.WorkMemberAsync(company, "Leonora Lead", "L. Lead (Acme)", cancellationToken);
        var viewer = await seed.WorkMemberAsync(company, "V. Viewer", "V. Viewer (Acme)", cancellationToken);
        var noGrant = await seed.WorkMemberAsync(company, "N. Grant", "N. Grant", cancellationToken);
        var teammate = await seed.WorkMemberAsync(company, "T. Mate", "T. Mate (Acme)", cancellationToken);
        var outsider = await seed.WorkMemberAsync(company, "O. Sider", "O. Sider (Acme)", cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Manager, lead, project, cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Member, viewer, project, cancellationToken); // 034: was Viewer. A Member: any project role reads the board and can be asked to review.
        await seed.ProjectGrantAsync(company, RoleIds.Manager, lead, second, cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Manager, teammate, other, cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Member, outsider, project, cancellationToken); // 034: was Viewer. A Member on no team: the role is not what the team board turns on.

        var suite = await seed.SuiteAsync(company, project, new SuiteRow("TS-1", 1, "Root", "APPROVED"), cancellationToken);
        Task<Guid> CaseAsync(string key, long keySeq, Guid owner) =>
            seed.WorkCaseAsync(company, project, suite, key, keySeq, owner, cancellationToken);
        var outstanding = await CaseAsync("TC-1", 1, lead);
        var finished = await CaseAsync("TC-2", 2, lead);
        var skipped = await CaseAsync("TC-3", 3, lead);
        var flagged = await CaseAsync("TC-4", 4, lead);

        var liveRun = await seed.WorkRunAsync(company, project, "TR-1", 1, "IN_PROGRESS", cancellationToken);
        var closedRun = await seed.WorkRunAsync(company, project, "TR-2", 2, "COMPLETED", cancellationToken);
        await seed.AssignedExecutionAsync(company, project, liveRun, outstanding, lead, cancellationToken);
        var recorded = await seed.AssignedExecutionAsync(company, project, liveRun, finished, lead, cancellationToken);
        await seed.RecordExecutionRowAsync(company, project, recorded, cancellationToken);
        await seed.AssignedExecutionAsync(company, project, closedRun, skipped, lead, cancellationToken);
        await seed.NeverExecutedSignalAsync(company, project, flagged, cancellationToken);

        var quarantined = await CaseAsync("TC-12", 12, viewer);
        var released = await CaseAsync("TC-13", 13, lead);
        await seed.CaseFlakeAsync(company, project, quarantined, Quarantine("0.7500", lead, "Flaky on Firefox"), cancellationToken);
        await seed.CaseFlakeAsync(company, project, flagged, Quarantine("0.5000", lead, "Races the login redirect"), cancellationToken);
        await seed.CaseFlakeAsync(company, project, released, new FlakeRow(8, 6, 3, "0.9000", false, null, null), cancellationToken);

        await seed.IssueRowAsync(company, project, "BRDA-1", 1, "Story", "Mine", null, cancellationToken);
        await seed.IssueRowAsync(company, project, "BRDA-2", 2, "Story", "Nobody's", null, cancellationToken);
        await seed.IssueRowAsync(company, project, "BRDA-3", 3, "Story", "Viewer's issue", null, cancellationToken);
        await seed.IssueRowAsync(company, project, "BRDA-4", 4, "Story", "Outsider's issue", null, cancellationToken);
        await seed.AssignIssueRowAsync(company, "BRDA-1", lead, "MEDIUM", cancellationToken);
        await seed.AssignIssueRowAsync(company, "BRDA-3", viewer, "MEDIUM", cancellationToken);
        await seed.AssignIssueRowAsync(company, "BRDA-4", outsider, "MEDIUM", cancellationToken);

        var underReview = await CaseAsync("TC-5", 5, lead);
        var answered = await CaseAsync("TC-6", 6, lead);
        var signedOff = await CaseAsync("TC-7", 7, lead);
        var gone = await CaseAsync("TC-8", 8, lead);
        await seed.SoftDeleteCaseAsync(company, gone, cancellationToken);
        await seed.CaseFlakeAsync(company, project, gone, Quarantine("0.6000", lead, "Deleted, and still quarantined"), cancellationToken);

        var reviewers = await TeamAsync(company, "Board Reviewers", viewer, lead);
        var delivery = await TeamAsync(company, "Delivery", lead, viewer, teammate);
        var quiet = await TeamAsync(company, "Quiet", noGrant);
        var empty = await TeamAsync(company, "Nobody");

        Task<Guid> ReviewAsync(string type, Guid subject, string state) =>
            seed.ReviewRowAsync(company, project, type, subject, state, viewer, cancellationToken);
        var openReview = await ReviewAsync("CASE", underReview, "IN_REVIEW");
        await seed.AskReviewerAsync(company, openReview, lead, viewer, cancellationToken);
        var answeredReview = await ReviewAsync("CASE", answered, "IN_REVIEW");
        await seed.AskReviewerAsync(company, answeredReview, lead, viewer, cancellationToken);
        await seed.PeerVerdictAsync(
            company, answeredReview, lead, Tcms.Http.Contract.ReviewVerdict.CHANGES_REQUESTED, cancellationToken);
        var closedReview = await ReviewAsync("CASE", signedOff, "APPROVED");
        await seed.AskReviewerAsync(company, closedReview, lead, viewer, cancellationToken);
        var deletedSubjectReview = await ReviewAsync("CASE", gone, "IN_REVIEW");
        await seed.AskReviewerAsync(company, deletedSubjectReview, lead, viewer, cancellationToken);
        var suiteReview = await ReviewAsync("SUITE", suite, "IN_REVIEW");
        await seed.AskTeamAsync(company, suiteReview, reviewers, viewer, cancellationToken);
        await seed.AskReviewerAsync(company, suiteReview, lead, viewer, cancellationToken);

        await OutstandingAsync(company, second, "TS-2", "TC-10", 10, "TR-3", 3, lead);
        var sibling = await seed.SuiteAsync(company, other, new SuiteRow("TS-3", 3, "Root", "APPROVED"), cancellationToken);
        var siblingRun = await seed.WorkRunAsync(company, other, "TR-4", 4, "IN_PROGRESS", cancellationToken);
        var unreachable = await seed.WorkCaseAsync(company, other, sibling, "TC-9", 9, lead, cancellationToken);
        await seed.AssignedExecutionAsync(company, other, siblingRun, unreachable, lead, cancellationToken);
        var teamElsewhere = await seed.WorkCaseAsync(company, other, sibling, "TC-11", 11, teammate, cancellationToken);
        await seed.AssignedExecutionAsync(company, other, siblingRun, teamElsewhere, teammate, cancellationToken);

        var umbraSuite = await seed.SuiteAsync(umbra, umbraProject, new SuiteRow("TS-1", 1, "Root", "APPROVED"), cancellationToken);
        var foreign = await seed.WorkCaseAsync(umbra, umbraProject, umbraSuite, "TC-1", 1, null, cancellationToken);
        await seed.CaseFlakeAsync(umbra, umbraProject, foreign, Quarantine("0.8000", lead, "Umbra's own decision"), cancellationToken);
        var foreignReview = await seed.ReviewRowAsync(umbra, umbraProject, "CASE", foreign, "IN_REVIEW", viewer, cancellationToken);
        await seed.AskReviewerAsync(umbra, foreignReview, lead, null, cancellationToken);
        var umbraTeam = await TeamAsync(umbra, "Umbra Delivery", lead);

        return new WorkBoardWorld
        {
            CompanyId = company,
            Project = project,
            OtherProject = other,
            SecondProject = second,
            UmbraProject = umbraProject,
            Lead = lead,
            Viewer = viewer,
            NoGrant = noGrant,
            Teammate = teammate,
            Outsider = outsider,
            Suite = suite,
            Flagged = flagged,
            Quarantined = quarantined,
            UnderReview = underReview,
            OpenReview = openReview,
            DeliveryTeam = delivery,
            QuietTeam = quiet,
            EmptyTeam = empty,
            UmbraTeam = umbraTeam,
        };
    }

    private static FlakeRow Quarantine(string score, Guid decider, string reason) => new(8, 6, 3, score, true, decider, reason);

    private async Task<Guid> TeamAsync(Guid companyId, string name, params Guid[] members)
    {
        var team = await seed.TeamAsync(companyId, name, cancellationToken);
        foreach (var member in members)
        {
            await seed.TeamMemberAsync(companyId, team, member, cancellationToken);
        }

        return team;
    }

    /// <summary>One suite, case, live run and unrecorded execution of the case, owned by and assigned to <paramref name="assignee"/>.</summary>
    private async Task OutstandingAsync(
        Guid companyId, Guid projectId, string suiteKey, string caseKey, long caseSeq, string runKey, long runSeq, Guid assignee)
    {
        var suite = await seed.SuiteAsync(companyId, projectId, new SuiteRow(suiteKey, runSeq - 1, "Root", "APPROVED"), cancellationToken);
        var testCase = await seed.WorkCaseAsync(companyId, projectId, suite, caseKey, caseSeq, assignee, cancellationToken);
        var run = await seed.WorkRunAsync(companyId, projectId, runKey, runSeq, "IN_PROGRESS", cancellationToken);
        await seed.AssignedExecutionAsync(companyId, projectId, run, testCase, assignee, cancellationToken);
    }
}
