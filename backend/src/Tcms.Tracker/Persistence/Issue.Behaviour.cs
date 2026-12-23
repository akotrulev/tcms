using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Sorting;

namespace Tcms.Tracker.Persistence;

/// <summary>
/// The writers of the Java <c>Issue</c>. <see cref="LockVersion"/> is bumped by hand, once per write; the rank is V5's trigger's.
/// </summary>
public sealed partial class Issue
{
    /// <summary>A new issue, in the status the caller resolved as the project's first by position.</summary>
    internal static Issue Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        string key,
        long keySeq,
        Guid typeId,
        Guid statusId,
        Guid? parentId,
        IssueEdit edit,
        IssuePlacement placement,
        bool agentEligible,
        Guid reporterId,
        string? idempotencyKey,
        DateTimeOffset now)
    {
        var created = new Issue
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            IssueKey = key,
            KeySeq = keySeq,
            TypeId = typeId,
            StatusId = statusId,
            ReporterId = reporterId,
            StatusEnteredAt = now.UtcDateTime,
            CreatedAt = now.UtcDateTime,
            CreatedBy = reporterId,
            CreatedIdempotencyKey = idempotencyKey,
            AgentEligible = agentEligible,
        };
        created.Write(edit, placement, parentId, reporterId, now);
        return created;
    }

    /// <summary>
    /// An issue brought from another tracker: the source's key and creation date, the project's own number, type and status.
    /// No source vocabulary maps onto a priority, so it is the one a create without a choice gets.
    /// </summary>
    /// <param name="rank">The backlog position taken from the source, or null to leave it to V5's trigger.</param>
    internal static Issue Imported(
        Guid id,
        Guid companyId,
        Guid projectId,
        string key,
        long keySeq,
        Guid typeId,
        Guid statusId,
        Guid? parentId,
        string title,
        string? description,
        Guid? stackId,
        Guid? releaseId,
        Guid? assigneeId,
        Guid? reporterId,
        Guid importedBy,
        DateTimeOffset createdAt,
        decimal? rank,
        DateTimeOffset now)
    {
        var imported = new Issue
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            IssueKey = key,
            KeySeq = keySeq,
            TypeId = typeId,
            StatusId = statusId,
            ParentId = parentId,
            Title = title,
            Description = description,
            AcceptanceCriteria = CriteriaColumn.ToJson([]),
            Priority = nameof(Http.Contract.Priority.MEDIUM),
            StackId = stackId,
            ReleaseId = releaseId,
            ReleaseIncludedAt = releaseId is null ? null : now.UtcDateTime,
            AssigneeId = assigneeId,
            ReporterId = reporterId,
            StatusEnteredAt = createdAt.UtcDateTime,
            CreatedAt = createdAt.UtcDateTime,
            CreatedBy = importedBy,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = importedBy,
        };
        if (rank is { } position)
        {
            imported.Rank = position;
        }

        return imported;
    }

    /// <summary>The fields <c>PATCH /issues/{key}</c> writes. Status is not among them, by design.</summary>
    internal void ApplyEdit(
        IssueEdit edit, IssuePlacement placement, Guid? parentId, string? prUrl, bool agentEligible, Guid actorId, DateTimeOffset now)
    {
        Write(edit, placement, parentId, actorId, now);
        PrUrl = prUrl;
        AgentEligible = agentEligible;
        LockVersion++;
    }

    /// <summary>The checklist with accepted refinement criteria added at its end (plan 048). Nothing else changes.</summary>
    internal void WriteCriteria(IReadOnlyList<AcceptanceCriteria> criteria, Guid actorId, DateTimeOffset now)
    {
        AcceptanceCriteria = CriteriaColumn.ToJson(criteria);
        Touch(actorId, now);
    }

    /// <summary>
    /// The must-test mark: the release the issue is in cannot close until it has passed. Part of the write it accompanies, so
    /// it bumps nothing of its own.
    /// </summary>
    internal void MarkMustTest(bool mustTest) => MustTest = mustTest;

    /// <summary>
    /// The area, audience and summary a create or PATCH sent, each marked <paramref name="confirmed"/> or not. An area given
    /// by hand answers any proposed one. Part of the write it accompanies, so it bumps nothing of its own.
    /// </summary>
    internal void WriteSorting(SortingWrite write, bool confirmed)
    {
        ArgumentNullException.ThrowIfNull(write);
        if (write.AreaSent)
        {
            AreaId = write.AreaId;
            AreaConfirmed = confirmed;
            ProposedArea = write.AreaId is null ? ProposedArea : null;
        }

        if (write.AudienceSent)
        {
            AudienceId = write.AudienceId;
            AudienceConfirmed = confirmed;
        }

        if (write.SummarySent)
        {
            Summary = write.Summary;
            SummaryConfirmed = confirmed;
        }
    }

    /// <summary>
    /// Starts, or starts over, the wait to be sorted: the instant is also the revision an answer echoes. No
    /// <see cref="LockVersion"/> bump, so queueing never refuses somebody's edit as stale. Only <c>SortRequest.Mark</c> calls it.
    /// </summary>
    internal void WaitForSorting(DateTimeOffset now)
    {
        SortRequestedAt = now.UtcDateTime;
        SortAttempts = 0;
    }

    /// <summary>A sorting run was handed the issue.</summary>
    internal void CountSortAttempt() => SortAttempts++;

    internal void StopWaitingForSorting()
    {
        SortRequestedAt = null;
        SortAttempts = 0;
    }

    /// <summary>
    /// What sorting's rules allowed, always unconfirmed. The stack is not here: it is a placement, so <see cref="Place"/> writes it.
    /// </summary>
    internal void Sort(SortingDecision decision, Guid actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (decision.AreaId is { } area)
        {
            AreaId = area;
            AreaConfirmed = false;
            ProposedArea = null;
        }

        if (decision.AudienceId is { } audience)
        {
            AudienceId = audience;
            AudienceConfirmed = false;
        }

        if (decision.Summary is { } summary)
        {
            Summary = summary;
            SummaryConfirmed = false;
        }

        ProposedArea = decision.ProposedArea ?? ProposedArea;
        Touch(actorId, now);
    }

    /// <summary>A Manager accepted the proposed name as this area. The value stays suggested.</summary>
    internal void AcceptProposedArea(Guid areaId, Guid actorId, DateTimeOffset now)
    {
        AreaId = areaId;
        AreaConfirmed = false;
        ProposedArea = null;
        Touch(actorId, now);
    }

    internal void DismissProposedArea(Guid actorId, DateTimeOffset now)
    {
        ProposedArea = null;
        Touch(actorId, now);
    }

    private void Touch(Guid actorId, DateTimeOffset now)
    {
        UpdatedBy = actorId;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }

    /// <summary>The mark of a stack somebody named. A change of stack by any other route leaves it unconfirmed.</summary>
    internal void MarkStack(bool confirmed) => StackConfirmed = confirmed;

    /// <summary>A person confirms the <paramref name="suggested"/> values as they stand; with none, nothing changes.</summary>
    internal bool ConfirmSorting(IReadOnlyList<SortingField> suggested, Guid actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(suggested);
        if (suggested.Count == 0)
        {
            return false;
        }

        AreaConfirmed |= suggested.Contains(SortingField.AREA);
        AudienceConfirmed |= suggested.Contains(SortingField.AUDIENCE);
        StackConfirmed |= suggested.Contains(SortingField.STACK);
        SummaryConfirmed |= suggested.Contains(SortingField.SUMMARY);
        UpdatedBy = actorId;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
        return true;
    }

    /// <summary>
    /// The move of stack, target release and "in the release" on its own, which <c>include</c> and <c>exclude</c> are. A row that is
    /// already in the same release keeps the moment it went in; one moved to another release is in it from now.
    /// </summary>
    internal void Place(IssuePlacement placement, Guid? actorId, DateTimeOffset now)
    {
        Apply(placement, now);
        if (placement.Included)
        {
            MergeWaiting = null;
        }

        UpdatedBy = actorId;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }

    /// <summary>
    /// The cut's move to the stack's next open release, as the issue stands: still targeting, or in it since it went in. Not
    /// <see cref="Place"/>, which restamps that moment for another release.
    /// </summary>
    internal void CarryTo(Guid releaseId, Guid actorId, DateTimeOffset now)
    {
        ReleaseId = releaseId;
        Touch(actorId, now);
    }

    /// <summary>
    /// The close's move of an issue that did not pass to the stack's open release: in it when the work is done, only targeting
    /// it when not. Its part belonged to the release it leaves.
    /// </summary>
    internal void CarryOver(Guid releaseId, bool done, Guid actorId, DateTimeOffset now)
    {
        ReleaseId = releaseId;
        ReleaseIncludedAt = done ? ReleaseIncludedAt : null;
        ReleasePart = null;
        ReleasePartAreaId = null;
        Touch(actorId, now);
    }

    /// <summary>
    /// The part of its area the issue is tested in, with the area it has now. No <c>updated_at</c>: a part is the release's
    /// arrangement and not an edit to the issue.
    /// </summary>
    internal void GivePart(short part, Guid? areaId)
    {
        ReleasePart = part;
        ReleasePartAreaId = areaId;
        LockVersion++;
    }

    /// <summary>
    /// The one move of <see cref="StatusId"/>, with the release effect the mover decided (<paramref name="placement"/>, the issue's
    /// own when there is none). <see cref="DoneAt"/> is set the first time a <c>DONE</c> status is reached and never cleared by a
    /// reopen; entering one clears the Blocked mark, because finished work is not blocked, and the merge-waiting mark, because the
    /// card has been finished. A null actor is a move made by automation.
    /// </summary>
    internal void MoveTo(Guid targetStatusId, bool targetIsDone, IssuePlacement placement, Guid? actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(placement);
        StatusId = targetStatusId;
        StatusEnteredAt = now.UtcDateTime;
        if (targetIsDone)
        {
            DoneAt ??= now.UtcDateTime;
            BlockedAt = null;
            BlockedReason = null;
            BlockedBy = null;
            MergeWaiting = null;
        }

        Apply(placement, now);
        UpdatedBy = actorId;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }

    /// <summary>A merged pull request could not finish the card: the mark says why. False when it already says so.</summary>
    internal bool WaitForMerge(MergeWaitingReason reason, DateTimeOffset now)
    {
        var text = reason.ToString();
        if (MergeWaiting == text)
        {
            return false;
        }

        MergeWaiting = text;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
        return true;
    }

    /// <summary>A delivering pull request opened: the card is no longer waiting for a merge. False when it was not.</summary>
    internal bool ClearMergeWaiting(DateTimeOffset now)
    {
        if (MergeWaiting is null)
        {
            return false;
        }

        MergeWaiting = null;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
        return true;
    }

    /// <summary>A backlog placement: no actor and no <c>updated_at</c>, because reordering is not an edit to the issue.</summary>
    internal void RankAt(decimal rank)
    {
        Rank = rank;
        LockVersion++;
    }

    internal void SoftDelete(Guid actorId, DateTimeOffset now)
    {
        DeletedAt = now.UtcDateTime;
        UpdatedBy = actorId;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }

    private void Write(IssueEdit edit, IssuePlacement placement, Guid? parentId, Guid actorId, DateTimeOffset now)
    {
        Title = edit.Title;
        Description = edit.Description;
        AcceptanceCriteria = CriteriaColumn.ToJson(edit.AcceptanceCriteria);
        Priority = edit.Priority.ToString();
        EstimateHours = edit.EstimateHours is { } hours ? Math.Round((decimal)hours, 2, MidpointRounding.AwayFromZero) : null;
        StartDate = edit.StartDate;
        TargetDate = edit.TargetDate;
        DueDate = edit.DueDate;
        Apply(placement, now);
        AssigneeId = edit.AssigneeId;
        ParentId = parentId;
        UpdatedBy = actorId;
        UpdatedAt = now.UtcDateTime;
    }

    private void Apply(IssuePlacement placement, DateTimeOffset now)
    {
        var sameRelease = placement.ReleaseId == ReleaseId;
        StackConfirmed &= placement.StackId == StackId;
        StackId = placement.StackId;
        ReleaseId = placement.ReleaseId;
        ReleaseIncludedAt = placement.ReleaseId is null || !placement.Included
            ? null
            : sameRelease ? ReleaseIncludedAt ?? now.UtcDateTime : now.UtcDateTime;
    }
}
