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
}
