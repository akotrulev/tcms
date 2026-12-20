using Tcms.Execution.Plans;

namespace Tcms.Execution.Persistence;

public sealed partial class TestPlan
{
    /// <summary>A new plan: a DRAFT at version 1, under the key already allocated for it.</summary>
    internal static TestPlan Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        string key,
        long keySeq,
        PlanEdit edit,
        string? entryCriteriaJson,
        string? exitCriteriaJson,
        Guid creatorId,
        string? idempotencyKey,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Key = key,
            KeySeq = keySeq,
            Name = edit.Name,
            Description = edit.Description,
            Status = PlanStatus.Draft,
            MilestoneName = edit.MilestoneName,
            MilestoneDate = edit.MilestoneDate,
            EntryCriteria = entryCriteriaJson,
            ExitCriteria = exitCriteriaJson,
            ScopeText = edit.ScopeText,
            OutOfScopeText = edit.OutOfScopeText,
            CurrentVersionNo = 1,
            CreatedAt = now.UtcDateTime,
            CreatedBy = creatorId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = creatorId,
            CreatedIdempotencyKey = idempotencyKey,
        };

    /// <summary>Scalars are taken as sent; a criteria list that was not sent keeps what the column holds.</summary>
    internal void ApplyEdit(PlanEdit edit, Guid actorId, DateTimeOffset now)
    {
        Name = edit.Name;
        Description = edit.Description;
        MilestoneName = edit.MilestoneName;
        MilestoneDate = edit.MilestoneDate;
        ScopeText = edit.ScopeText;
        OutOfScopeText = edit.OutOfScopeText;
        EntryCriteria = PlanCriteria.Serialize(edit.EntryCriteria) ?? EntryCriteria;
        ExitCriteria = PlanCriteria.Serialize(edit.ExitCriteria) ?? ExitCriteria;
        Touch(actorId, now);
    }

    internal void StampVersion(int versionNo) => CurrentVersionNo = versionNo;

    /// <summary>The demotion of an edited approval. It rides the edit's version bump.</summary>
    internal void ReturnToDraftWithEdit() => Status = PlanStatus.Draft;

    internal void ApplyStatus(string target, Guid actorId, DateTimeOffset now)
    {
        Status = target;
        Touch(actorId, now);
    }

    internal void ApplyArchived(bool archived, Guid actorId, DateTimeOffset now)
    {
        ArchivedAt = archived ? now.UtcDateTime : null;
        Touch(actorId, now);
    }

    internal void SoftDelete(Guid actorId, DateTimeOffset now)
    {
        DeletedAt = now.UtcDateTime;
        Touch(actorId, now);
    }

    private void Touch(Guid actorId, DateTimeOffset now)
    {
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = actorId;
        LockVersion++;
    }
}
