using System.Diagnostics;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Execution.Runs;
using Tcms.Http.Telemetry;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ScheduleRow = Tcms.Execution.Persistence.RunSchedule;

namespace Tcms.Execution.Schedules;

/// <summary>
/// The Java <c>RunScheduleFiringService</c>. A fire is one unit of work: the row is re-read inside it, the run is made through
/// <see cref="RunCreateService"/> (so the pins, the approval gate and the audit row are the ones a run made by hand gets), and the
/// next fire time advances whether or not a run was made. A refusal is recorded on the schedule, never thrown. The idempotency
/// key is the schedule and the slot, so one slot can never make two checklists.
/// </summary>
internal sealed partial class RunScheduleFiring(
    TcmsDbContext db,
    ProjectScope scope,
    RunCreateService runs,
    AfterCommit afterCommit,
    ILogger<RunScheduleFiring> logger) : IRunScheduleFiring
{
    private const string IdempotencyPrefix = "schedule:";
    private const string Fired = "fired";
    private const string Failed = "failed";
    private const string Skipped = "skipped";
    private const string Archived =
        "This project is archived, so the schedule did not run. Unarchive the project to start it again.";
    private const string LostGrant = "The schedule's owner no longer has permission to create runs in this project, so it did not "
        + "run. Re-create the schedule as somebody who does.";
    private const string LostProject = "The project is no longer visible to the schedule's owner, so the schedule did not run.";
    private const string UnreadableScope = "The schedule's saved scope could not be read, so it did not run.";
    private const string NoReason = "The schedule produced no run, and gave no reason.";

    public async Task<IReadOnlyList<Guid>> DueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var instant = now.UtcDateTime;
        return await db.Set<ScheduleRow>().AsNoTracking()
            .Where(schedule => schedule.Enabled && schedule.NextFireAt <= instant)
            .OrderBy(schedule => schedule.NextFireAt).ThenBy(schedule => schedule.Id)
            .Select(schedule => schedule.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task FireAsync(Guid scheduleId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        using var activity = ExecutionTelemetry.Source.StartActivity(ExecutionTelemetry.ScheduleFireSpan);
        try
        {
            var outcome = await FireInOneUnitAsync(scheduleId, now, activity, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            CountFire(Failed);
            throw;
        }
    }

    /// <summary>The run's name: the schedule's, cut so that the slot's date in the schedule's own zone still fits.</summary>
    internal static string NameFor(string scheduleName, DateTimeOffset slot, string zoneId)
    {
        var local = TimeZoneInfo.ConvertTime(slot, CronSchedule.ZoneOf(zoneId) ?? TimeZoneInfo.Utc);
        var suffix = " — " + local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var room = RunEdit.MaxName - suffix.Length;
        if (scheduleName.Length <= room)
        {
            return scheduleName + suffix;
        }

        // Never between the halves of a surrogate pair: the database refuses the lone half, on every tick.
        var cut = char.IsHighSurrogate(scheduleName[room - 1]) ? room - 1 : room;
        return string.Concat(scheduleName.AsSpan(0, cut), suffix);
    }

    /// <summary>What a run create means for the schedule that asked for it.</summary>
    internal static Attempt AttemptOf(RunWrite outcome) => outcome switch
    {
        RunWrite.Created created => new Attempt.Ran(created.View.Id),
        // Another instance won this slot, or a retry followed a partial failure: the run exists, once.
        RunWrite.Replayed replayed => new Attempt.Ran(replayed.View.Id),
        RunWrite.Invalid invalid => new Attempt.NoRun("invalid", invalid.Errors.Values.SelectMany(messages => messages).FirstOrDefault() ?? NoReason),
        RunWrite.Gated gated => new Attempt.NoRun("approval_gate", gated.Message),
        RunWrite.Refused refused => new Attempt.NoRun("refused", refused.Message),
        RunWrite.Forbidden => new Attempt.NoRun("lost_grant", LostGrant),
        RunWrite.NotFound => new Attempt.NoRun("lost_project", LostProject),
        _ => throw new InvalidOperationException($"A {outcome.Name} run write cannot come from a create."),
    };

    private async Task<string> FireInOneUnitAsync(
        Guid scheduleId, DateTimeOffset now, Activity? activity, CancellationToken cancellationToken)
    {
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var schedule = await db.Set<ScheduleRow>().SingleOrDefaultAsync(row => row.Id == scheduleId, cancellationToken);
        // Asked again here: two instances can read the same due row between the poll and this unit of work.
        if (schedule is not { Enabled: true, NextFireAt: { } due } || due > now.UtcDateTime)
        {
            return Skipped;
        }

        activity?.SetTag(TelemetryAttributes.CompanyId, schedule.CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, schedule.ProjectId);
        activity?.SetTag(TelemetryAttributes.UserId, schedule.CreatedBy);

        var attempt = await AttemptAsync(schedule, Instant.Of(due), cancellationToken);
        var next = CronSchedule.NextFireOf(schedule.CronExpression, schedule.ZoneId, now);
        if (next is null)
        {
            LogNeverAgain(schedule.Id);
        }

        var outcome = Apply(schedule, attempt, now, next);
        await db.SaveChangesAsync(cancellationToken);
        await afterCommit.RunAsync(db, _ => CountedAsync(outcome), cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return outcome;
    }

    private string Apply(ScheduleRow schedule, Attempt attempt, DateTimeOffset now, DateTimeOffset? next)
    {
        if (attempt is Attempt.Ran ran)
        {
            schedule.RecordFire(ran.RunId, now, next);
            return Fired;
        }

        var refused = (Attempt.NoRun)attempt;
        schedule.RecordFireFailure(refused.Message, next);
        LogNoRun(schedule.Id, refused.Reason);
        return Failed;
    }

    private async Task<Attempt> AttemptAsync(ScheduleRow schedule, DateTimeOffset slot, CancellationToken cancellationToken)
    {
        var gate = await scope.WriteGateAsync(
            schedule.CreatedBy, schedule.ProjectId, RunCreateService.CreateRun, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return AttemptOf(gate == ProjectScope.Gate.Denied ? new RunWrite.Forbidden() : new RunWrite.NotFound());
        }

        // Archiving blocks no other write, so this is a rule about schedules and not about creating a run.
        if (await db.Set<ProjectEntity>()
                .AnyAsync(project => project.Id == schedule.ProjectId && project.ArchivedAt != null, cancellationToken))
        {
            return new Attempt.NoRun("archived", Archived);
        }

        if (RunScopeDocument.Read(schedule.ScopeRequest) is not { } requested)
        {
            return new Attempt.NoRun("unreadable_scope", UnreadableScope);
        }

        var body = new RunWriteBody(
            Name: NameFor(schedule.Name, slot, schedule.ZoneId),
            PlanId: requested.PlanId,
            ConfigurationId: schedule.ConfigurationId,
            ReleaseVersion: null,
            ReleaseStack: null,
            BuildNumber: null,
            CommitSha: null,
            Branch: null,
            CaseIds: [.. requested.CaseIds.Select(id => (Guid?)id)],
            SuiteIds: [.. requested.SuiteIds.Select(id => (Guid?)id)],
            Tags: [.. requested.Tags],
            AssigneeId: schedule.AssigneeId,
            // A person's documented decision in the moment; a schedule cannot make it for every night to come.
            OverrideApprovalGate: null);
        var key = IdempotencyPrefix + schedule.Id.ToString("D") + ":" + slot.ToString("O", CultureInfo.InvariantCulture);
        return AttemptOf(await runs.CreateScheduledAsync(schedule.CreatedBy, schedule.ProjectId, body, key, cancellationToken));
    }

    private static Task CountedAsync(string outcome)
    {
        CountFire(outcome);
        return Task.CompletedTask;
    }

    private static void CountFire(string outcome) =>
        ExecutionTelemetry.SchedulesFired.Add(1, new TagList { { TelemetryAttributes.Outcome, outcome } });

    [LoggerMessage(Level = LogLevel.Warning, Message = "Run schedule {ScheduleId} made no run: {Reason}")]
    private partial void LogNoRun(Guid scheduleId, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Run schedule {ScheduleId} has no next fire time and will not fire again")]
    private partial void LogNeverAgain(Guid scheduleId);

    /// <summary>A fire that made (or found) its run, or the sentence recorded when it did not.</summary>
    internal abstract record Attempt
    {
        internal sealed record Ran(Guid RunId) : Attempt;

        /// <param name="Reason">A fixed code for the log: the message can quote case keys.</param>
        internal sealed record NoRun(string Reason, string Message) : Attempt;
    }
}
