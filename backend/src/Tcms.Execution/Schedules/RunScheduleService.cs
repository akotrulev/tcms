using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Execution.Runs;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ScheduleRow = Tcms.Execution.Persistence.RunSchedule;
using ScheduleView = Tcms.Http.Contract.RunSchedule;

namespace Tcms.Execution.Schedules;

/// <summary>
/// The standing requests for a run — the Java <c>RunScheduleService</c>. A schedule is delegated run creation, so the writes ask
/// for <c>result:submit</c> and reading asks only that the project be visible.
/// </summary>
internal sealed class RunScheduleService(
    TcmsDbContext db,
    ProjectScope scope,
    ExecutionPeople people,
    ConfigurationService configurations,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IRunScheduleService
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The project's schedules by name; null when the caller cannot see the project.</summary>
    public async Task<IReadOnlyList<ScheduleView>?> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        var rows = await db.Set<ScheduleRow>().AsNoTracking()
            .Where(schedule => schedule.ProjectId == projectId)
            .OrderBy(schedule => schedule.Name).ThenBy(schedule => schedule.Id)
            .ToListAsync(cancellationToken);
        return await ViewsOfAsync(projectId, rows, cancellationToken);
    }

    public async Task<ScheduleView?> ReadAsync(Guid userId, Guid projectId, Guid scheduleId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        return await InProjectAsync(projectId, scheduleId, cancellationToken) is { } schedule
            ? await ViewOfAsync(schedule, cancellationToken)
            : null;
    }

    public async Task<RunScheduleWrite> CreateAsync(
        Guid userId, Guid projectId, RunScheduleBody body, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        var validated = await ValidateAsync(projectId, body, cancellationToken);
        if (validated is RunScheduleEdit.Outcome.Invalid invalid)
        {
            return new RunScheduleWrite.Invalid(invalid.Errors);
        }

        var edit = ((RunScheduleEdit.Outcome.Valid)validated).Edit;
        var now = time.GetUtcNow();
        var created = ScheduleRow.Create(
            ids.NewId(), CompanyId, projectId, edit, CronSchedule.NextFireOf(edit.CronExpression, edit.ZoneId, now), userId, now);
        db.Add(created);
        Audit(userId, created, "run_schedule.created", now);
        await db.SaveChangesAsync(cancellationToken);
        return new RunScheduleWrite.Created(await ViewOfAsync(created, cancellationToken));
    }

    /// <summary>A total replace. The next fire is recomputed from now, so a corrected cadence takes effect at once.</summary>
    public Task<RunScheduleWrite> UpdateAsync(
        Guid userId, Guid projectId, Guid scheduleId, RunScheduleBody body, CancellationToken cancellationToken) =>
        RunScheduleWrite.OrStaleAsync(async () =>
        {
            if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (await InProjectAsync(projectId, scheduleId, cancellationToken) is not { } schedule)
            {
                return new RunScheduleWrite.NotFound();
            }

            var validated = await ValidateAsync(projectId, body, cancellationToken);
            if (validated is RunScheduleEdit.Outcome.Invalid invalid)
            {
                return new RunScheduleWrite.Invalid(invalid.Errors);
            }

            var edit = ((RunScheduleEdit.Outcome.Valid)validated).Edit;
            var now = time.GetUtcNow();
            schedule.Replace(edit, CronSchedule.NextFireOf(edit.CronExpression, edit.ZoneId, now), userId, now);
            Audit(userId, schedule, "run_schedule.updated", now);
            await db.SaveChangesAsync(cancellationToken);
            return new RunScheduleWrite.Updated(await ViewOfAsync(schedule, cancellationToken));
        });

    /// <summary>Removes the standing request only: the runs it made are ordinary runs and outlive it.</summary>
    public Task<RunScheduleWrite> DeleteAsync(
        Guid userId, Guid projectId, Guid scheduleId, CancellationToken cancellationToken) =>
        RunScheduleWrite.OrStaleAsync(async () =>
        {
            if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
            {
                return refused;
            }

            if (await InProjectAsync(projectId, scheduleId, cancellationToken) is not { } schedule)
            {
                return new RunScheduleWrite.NotFound();
            }

            Audit(userId, schedule, "run_schedule.deleted", time.GetUtcNow());
            db.Remove(schedule);
            await db.SaveChangesAsync(cancellationToken);
            return new RunScheduleWrite.Deleted();
        });

    private async Task<RunScheduleWrite?> RefusalAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        RunScheduleWrite.RefusedBy(
            await scope.WriteGateAsync(userId, projectId, RunCreateService.CreateRun, cancellationToken));

    private Task<ScheduleRow?> InProjectAsync(Guid projectId, Guid scheduleId, CancellationToken cancellationToken) =>
        db.Set<ScheduleRow>()
            .SingleOrDefaultAsync(schedule => schedule.ProjectId == projectId && schedule.Id == scheduleId, cancellationToken);

    /// <summary>The assignee is asked of the membership, and the configuration of the project's own list.</summary>
    private async Task<RunScheduleEdit.Outcome> ValidateAsync(
        Guid projectId, RunScheduleBody body, CancellationToken cancellationToken)
    {
        var assigneeExists = body.AssigneeId is { } assignee
            && await people.IsActiveMemberAsync(CompanyId, assignee, cancellationToken);
        var configurationOk = body.ConfigurationId is { } configurationId
            && (await configurations.OfAsync(projectId, cancellationToken)).Any(candidate => candidate.Id == configurationId);
        return RunScheduleEdit.Validate(body, assigneeExists, configurationOk);
    }

    private void Audit(Guid userId, ScheduleRow schedule, string action, DateTimeOffset now)
    {
        var changes = new JsonObject
        {
            ["name"] = schedule.Name,
            ["cronExpression"] = schedule.CronExpression,
            ["zoneId"] = schedule.ZoneId,
            ["enabled"] = schedule.Enabled,
        };
        db.Add(AuditEventEntity.Record(
            ids.NewId(), schedule.CompanyId, schedule.ProjectId, userId, token.Token?.TokenId, action, "run_schedule",
            [schedule.Id], changes.ToJsonString(), now));
    }

    private async Task<ScheduleView> ViewOfAsync(ScheduleRow schedule, CancellationToken cancellationToken) =>
        (await ViewsOfAsync(schedule.ProjectId, [schedule], cancellationToken))[0];

    /// <summary>The people and the run keys once for the whole list. A deleted run has no key, so no link is offered to it.</summary>
    private async Task<IReadOnlyList<ScheduleView>> ViewsOfAsync(
        Guid projectId, IReadOnlyList<ScheduleRow> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var userIds = rows.Select(row => row.CreatedBy).Concat(rows.Select(row => row.AssigneeId).OfType<Guid>()).ToHashSet();
        var named = await people.ResolveAsync(CompanyId, userIds, cancellationToken);
        var runIds = rows.Select(row => row.LastRunId).OfType<Guid>().ToHashSet();
        var runKeys = runIds.Count == 0
            ? []
            : await db.LiveRuns(projectId)
                .Where(run => runIds.Contains(run.Id))
                .ToDictionaryAsync(run => run.Id, run => run.Key, cancellationToken);

        return [.. rows.Select(row => View(row, named, runKeys))];
    }

    private static ScheduleView View(
        ScheduleRow row, ExecutionPeople.PeopleIndex named, IReadOnlyDictionary<Guid, string> runKeys) =>
        new(
            assigneeId: row.AssigneeId,
            assigneeName: named[row.AssigneeId]?.DisplayName,
            configurationId: row.ConfigurationId,
            createdAt: Instant.Of(row.CreatedAt),
            createdBy: row.CreatedBy,
            createdByName: named[row.CreatedBy]?.DisplayName,
            cronExpression: row.CronExpression,
            enabled: row.Enabled,
            id: row.Id,
            lastFiredAt: Instant.Of(row.LastFiredAt),
            lastFireError: row.LastFireError,
            lastRunId: row.LastRunId,
            lastRunKey: row.LastRunId is { } runId ? runKeys.GetValueOrDefault(runId) : null,
            name: row.Name,
            nextFireAt: Instant.Of(row.NextFireAt),
            projectId: row.ProjectId,
            scope: RunScopeDocument.Read(row.ScopeRequest)
                ?? throw new InvalidOperationException($"Run schedule {row.Id} has an unreadable scope document."),
            zoneId: row.ZoneId);
}
