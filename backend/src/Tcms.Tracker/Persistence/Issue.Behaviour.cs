using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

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
        StackId = placement.StackId;
        ReleaseId = placement.ReleaseId;
        ReleaseIncludedAt = placement.ReleaseId is null || !placement.Included
            ? null
            : sameRelease ? ReleaseIncludedAt ?? now.UtcDateTime : now.UtcDateTime;
    }
}
