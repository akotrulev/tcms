using Tcms.Execution.Schedules;

namespace Tcms.Execution.Persistence;

public sealed partial class RunSchedule
{
    /// <param name="nextFireAt">Computed by <see cref="CronSchedule.NextFireOf"/>; null when it will never fire.</param>
    /// <param name="ownerId">The authority every later fire is gated as, never the actor of what a fire writes.</param>
    internal static RunSchedule Create(
        Guid id, Guid companyId, Guid projectId, RunScheduleEdit edit, DateTimeOffset? nextFireAt, Guid ownerId, DateTimeOffset now)
    {
        var created = new RunSchedule
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            CreatedAt = now.UtcDateTime,
            CreatedBy = ownerId,
        };
        created.State(edit, nextFireAt, ownerId, now);
        return created;
    }

    /// <summary>A total replace: an omitted assignee or configuration clears it.</summary>
    internal void Replace(RunScheduleEdit edit, DateTimeOffset? nextFireAt, Guid editorId, DateTimeOffset now)
    {
        State(edit, nextFireAt, editorId, now);
        LockVersion++;
    }

    /// <summary>A fire made, or replayed, a run. No <c>updated_at</c> stamp: nobody edited the schedule.</summary>
    internal void RecordFire(Guid runId, DateTimeOffset firedAt, DateTimeOffset? nextFireAt)
    {
        LastRunId = runId;
        LastFiredAt = firedAt.UtcDateTime;
        LastFireError = null;
        NextFireAt = nextFireAt?.UtcDateTime;
        LockVersion++;
    }

    /// <summary><c>last_fired_at</c> stays: it means when a run last happened.</summary>
    internal void RecordFireFailure(string reason, DateTimeOffset? nextFireAt)
    {
        LastFireError = reason;
        NextFireAt = nextFireAt?.UtcDateTime;
        LockVersion++;
    }

    private void State(RunScheduleEdit edit, DateTimeOffset? nextFireAt, Guid editorId, DateTimeOffset now)
    {
        Name = edit.Name;
        CronExpression = edit.CronExpression;
        ZoneId = edit.ZoneId;
        ScopeRequest = edit.ScopeRequest;
        ConfigurationId = edit.ConfigurationId;
        AssigneeId = edit.AssigneeId;
        Enabled = edit.Enabled;
        NextFireAt = nextFireAt?.UtcDateTime;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = editorId;
    }
}
