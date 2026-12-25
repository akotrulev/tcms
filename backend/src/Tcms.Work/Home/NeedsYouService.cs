using System.Diagnostics;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Work.Home;

/// <summary>
/// What waits on the caller (spec 049): every kind read over the projects they may see, each item theirs or anyone's, and what
/// waits on somebody else left out.
/// </summary>
internal sealed class NeedsYouService(
    ProjectScope scope,
    NeedsYouFacts facts,
    BoardFacts boardFacts,
    IProjectAccess access,
    ICompanyContext companyContext,
    TimeProvider time)
{
    /// <summary>What a Manager of a project holds and a Member does not.</summary>
    private const string ManagerPermission = "project:settings";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The list, or null when <paramref name="projectId"/> names no project the caller may see that is not archived.</summary>
    public async Task<NeedsYou?> ReadAsync(Guid userId, Guid? projectId, CancellationToken cancellationToken)
    {
        using var activity = WorkTelemetry.Source.StartActivity(WorkTelemetry.HomeNeedsYouSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        if (projectId is { } narrowedTo)
        {
            activity?.SetTag(TelemetryAttributes.ProjectId, narrowedTo);
        }

        try
        {
            if (await scope.CurrentAsync(userId, projectId, cancellationToken) is not { } projects)
            {
                activity?.SetTag(TelemetryAttributes.Outcome, "not_found");
                return null;
            }

            var list = HomeRules.Listed(await WaitingAsync(userId, projects, cancellationToken));
            activity?.SetTag(TelemetryAttributes.Outcome, "success");
            activity?.SetTag(WorkTelemetry.ItemsTag, list.Total);
            return list;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>
    /// Every item of <paramref name="projects"/> that waits on the caller or on anyone, uncapped and unordered; the caller has
    /// passed the project gate. <see cref="TodayService"/> ranks the same items.
    /// </summary>
    internal async Task<IReadOnlyList<NeedsYouItem>> WaitingAsync(
        Guid userId, IReadOnlyList<ProjectEntity> projects, CancellationToken cancellationToken)
    {
        if (projects.Count == 0)
        {
            return [];
        }

        var reading = new Reading(userId, projects.ToDictionary(project => project.Id, project => project.Key));
        var ids = projects.Select(project => project.Id).ToArray();
        var now = time.GetUtcNow();
        var areas = await facts.ProposedAreasAsync(ids, cancellationToken);
        var aiJobs = await facts.PendingAiJobsAsync(ids, userId, now, cancellationToken);
        var managed = await ManagedAsync(
            userId,
            areas.Select(row => row.ProjectId).Concat(aiJobs.Select(row => row.ProjectId)),
            cancellationToken);
        return
        [
            .. reading.FailedIssues(await facts.FailedIssuesAsync(ids, cancellationToken)),
            .. reading.RunChecks(await facts.RunChecksAsync(ids, cancellationToken)),
            .. reading.RunAssumptions(await facts.RunAssumptionsAsync(ids, cancellationToken)),
            .. reading.Findings(await facts.OpenFindingsAsync(ids, cancellationToken)),
            .. reading.UnownedParts(await facts.UnownedPartsAsync(ids, cancellationToken)),
            .. reading.BlockedCloses(await facts.BlockedClosesAsync(ids, cancellationToken)),
            .. reading.BlockedIssues(await facts.BlockedIssuesAsync(ids, cancellationToken)),
            .. reading.WaitingMerges(await facts.WaitingMergesAsync(ids, cancellationToken)),
            .. reading.ProposedAreas(areas, managed),
            .. reading.Refinements(
                NeedsYouKind.REFINEMENT_ITEMS, await facts.RefinementItemsAsync(ids, cancellationToken)),
            .. reading.Refinements(
                NeedsYouKind.REFINEMENT_QUESTION, await facts.RefinementQuestionsAsync(ids, cancellationToken)),
            .. reading.CaseReviews(await facts.CaseReviewsAsync(ids, cancellationToken)),
            .. reading.CaseProposals(await facts.CaseProposalsAsync(ids, cancellationToken)),
            .. reading.RequestedReviews(await boardFacts.PendingReviewsAsync(ids, cancellationToken)),
            .. reading.WaitingAiWork(aiJobs, managed),
            .. reading.FailedAiWork(
                await facts.FailedAiJobsAsync(ids, now - HomeRules.FailedAiWorkWindow, now, cancellationToken)),
        ];
    }

    /// <summary>Which of the projects the caller is a Manager of, asked only about those where it decides something.</summary>
    private async Task<IReadOnlySet<Guid>> ManagedAsync(
        Guid userId, IEnumerable<Guid> projectIds, CancellationToken cancellationToken)
    {
        var managed = new HashSet<Guid>();
        foreach (var projectId in projectIds.Distinct())
        {
            if (await access.CanDoAsync(userId, projectId, ManagerPermission, cancellationToken))
            {
                managed.Add(projectId);
            }
        }

        return managed;
    }

    /// <summary>One caller's reading of the rows: whose each is, and the item it makes.</summary>
    private sealed class Reading(Guid userId, IReadOnlyDictionary<Guid, string> projectKeys)
    {
        public IEnumerable<NeedsYouItem> FailedIssues(IEnumerable<FailedIssueRow> rows) =>
            from row in rows
            let owner = HomeRules.OwnerOf(userId, HomeRules.OwnersOf(row.Retest ? row.PartOwnerId : row.AssigneeId))
            where owner is not null
            let kind = row.Retest ? NeedsYouKind.RETEST : NeedsYouKind.VERDICT_FAILED
            let since = row.Retest ? row.StatusEnteredAt : row.JudgedAt
            select Item(kind, owner.Value, row.ProjectId, row.Text, since) with
            {
                IssueKey = row.IssueKey,
                ReleaseId = row.ReleaseId,
            };

        public IEnumerable<NeedsYouItem> RunChecks(IEnumerable<RunCheckRow> rows) =>
            from row in rows
            let owner = HomeRules.RunOwnerOf(userId, row.PartOwnerId, row.StartedBy)
            where owner is not null
            select Item(NeedsYouKind.RUN_CHECK, owner.Value, row.ProjectId, row.Text, row.FinishedAt) with
            {
                IssueKey = row.IssueKey,
                ReleaseId = row.ReleaseId,
                RunId = row.RunId,
            };

        public IEnumerable<NeedsYouItem> RunAssumptions(IEnumerable<RunAssumptionsRow> rows) =>
            from row in rows
            let owner = HomeRules.RunOwnerOf(userId, row.PartOwnerId, row.StartedBy)
            where owner is not null
            let title = HomeRules.PartTitle(row.StackName, row.Version, row.AreaName, row.Part)
            select Item(NeedsYouKind.RUN_ASSUMPTION, owner.Value, row.ProjectId, title, row.FinishedAt) with
            {
                Count = row.Unconfirmed,
                ReleaseId = row.ReleaseId,
                RunId = row.RunId,
            };

        public IEnumerable<NeedsYouItem> Findings(IEnumerable<OpenFindingRow> rows) =>
            from row in rows
            let owner = HomeRules.OwnerOf(userId, HomeRules.OwnersOf(row.OwnerId))
            where owner is not null
            let kind = row.Kind == nameof(FindingKind.QUESTION) ? NeedsYouKind.FINDING_QUESTION : NeedsYouKind.FINDING
            select Item(kind, owner.Value, row.ProjectId, row.Title, row.CreatedAt) with
            {
                FindingId = row.FindingId,
                ReleaseId = row.ReleaseId,
            };

        public IEnumerable<NeedsYouItem> UnownedParts(IEnumerable<UnownedPartRow> rows) =>
            from row in rows
            let title = HomeRules.PartTitle(row.StackName, row.Version, row.AreaName, row.Part)
            select Item(NeedsYouKind.AREA_UNOWNED, NeedsYouOwner.ANYONE, row.ProjectId, title, row.CutAt) with
            {
                ReleaseId = row.ReleaseId,
            };

        public IEnumerable<NeedsYouItem> BlockedCloses(IEnumerable<BlockedCloseRow> rows) =>
            from row in rows
            let title = HomeRules.ReleaseTitle(row.StackName, row.Version)
            select Item(NeedsYouKind.CLOSE_BLOCKED, NeedsYouOwner.ANYONE, row.ProjectId, title, row.ProductionAt) with
            {
                ReleaseId = row.ReleaseId,
            };

        public IEnumerable<NeedsYouItem> BlockedIssues(IEnumerable<BlockedIssueRow> rows) =>
            from row in rows
            let owner = HomeRules.OwnerOf(userId, HomeRules.OwnersOf(row.AssigneeId))
            where owner is not null
            select Item(NeedsYouKind.ISSUE_BLOCKED, owner.Value, row.ProjectId, row.Text, row.BlockedAt) with
            {
                IssueKey = row.IssueKey,
            };

        public IEnumerable<NeedsYouItem> WaitingMerges(IEnumerable<WaitingMergeRow> rows) =>
            from row in rows
            let owner = row.Reason == nameof(MergeWaitingReason.NEEDS_SECOND_PERSON)
                ? HomeRules.SecondPersonOwnerOf(userId, row.AssigneeId)
                : HomeRules.OwnerOf(userId, HomeRules.OwnersOf(row.AssigneeId))
            where owner is not null
            select Item(NeedsYouKind.MERGE_WAITING, owner.Value, row.ProjectId, row.Text, row.Since) with
            {
                IssueKey = row.IssueKey,
            };

        public IEnumerable<NeedsYouItem> ProposedAreas(IEnumerable<ProposedAreaRow> rows, IReadOnlySet<Guid> managed) =>
            from row in rows
            let owner = HomeRules.ProposedAreaOwnerOf(managed.Contains(row.ProjectId))
            where owner is not null
            select Item(NeedsYouKind.AREA_PROPOSED, owner.Value, row.ProjectId, row.Name, row.Since);

        public IEnumerable<NeedsYouItem> Refinements(NeedsYouKind kind, IEnumerable<RefinementRow> rows) =>
            from row in rows
            let owner = HomeRules.RefinementOwnerOf(userId, row.FiledBy, row.ByServerAgent)
            where owner is not null
            select Item(kind, owner.Value, row.ProjectId, row.Text, row.Since) with
            {
                IssueKey = row.IssueKey,
            };

        public IEnumerable<NeedsYouItem> CaseReviews(IEnumerable<CaseReviewRow> rows) =>
            from row in rows
            let owner = HomeRules.CaseReviewOwnerOf(userId, row.InCutRelease, row.PartOwnerId, row.AssigneeId)
            where owner is not null
            select Item(NeedsYouKind.CASE_REVIEW, owner.Value, row.ProjectId, row.Text, row.Since) with
            {
                IssueKey = row.IssueKey,
            };

        public IEnumerable<NeedsYouItem> CaseProposals(IEnumerable<CaseProposalsRow> rows) =>
            from row in rows
            select Item(NeedsYouKind.CASE_PROPOSAL, NeedsYouOwner.ANYONE, row.ProjectId, row.Title, row.Since) with
            {
                Count = row.Waiting,
            };

        /// <summary>One item a review, however many ways the caller was asked.</summary>
        public IEnumerable<NeedsYouItem> RequestedReviews(IEnumerable<PendingReview> rows) =>
            from row in rows
            where row.ReviewerId == userId
            group row by row.ReviewId
            into asked
            let review = asked.First()
            let since = asked.Min(row => row.AskedAt)
            select Item(NeedsYouKind.REVIEW_REQUESTED, NeedsYouOwner.YOU, review.ProjectId, review.SubjectTitle, since) with
            {
                ReviewId = review.ReviewId,
            };

        /// <summary>One item a project and reason: the rows hold one for each, and a queued one waits on nobody.</summary>
        public IEnumerable<NeedsYouItem> WaitingAiWork(IEnumerable<PendingAiJobsRow> rows, IReadOnlySet<Guid> managed) =>
            from row in rows
            let reason = HomeRules.WaitingReasonOf(row.Unattended, row.Agent)
            where reason is not null
            let owner = HomeRules.WaitingOwnerOf(reason.Value, managed.Contains(row.ProjectId))
            select Item(NeedsYouKind.AI_WAITING, owner, row.ProjectId, row.Title, row.Since) with
            {
                Count = row.Jobs,
                WaitingReason = reason,
            };

        public IEnumerable<NeedsYouItem> FailedAiWork(IEnumerable<FailedAiJobRow> rows) =>
            from row in rows
            let owner = HomeRules.OwnerOf(userId, HomeRules.OwnersOf(row.RequestedBy))
            where owner is not null
            select Item(NeedsYouKind.AI_FAILED, owner.Value, row.ProjectId, row.Title, row.FailedAt);

        /// <summary>An item of one cause with no subject yet; each kind adds what it is about.</summary>
        private NeedsYouItem Item(
            NeedsYouKind kind, NeedsYouOwner owner, Guid projectId, string title, DateTimeOffset since) =>
            new(
                count: 1, findingId: null, issueKey: null, kind, owner, projectId, projectKeys[projectId], releaseId: null,
                reviewId: null, runId: null, since, title, waitingReason: null);
    }
}
