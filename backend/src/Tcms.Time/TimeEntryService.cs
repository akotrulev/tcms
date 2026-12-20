using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using EntryRow = Tcms.Time.Persistence.TimeEntry;
using EntryView = Tcms.Http.Contract.TimeEntry;
using PeriodRow = Tcms.Time.Persistence.TimesheetPeriod;
using SettingsRow = Tcms.Project.Persistence.ProjectSettings;

namespace Tcms.Time;

/// <summary>
/// Logging, amending and removing an hour — the Java <c>TimeEntryService</c>. A submitted or approved period refuses every write
/// with a 409. The caller never chooses the person, the company or the period: the period is derived from the date.
/// </summary>
internal sealed class TimeEntryService(
    TcmsDbContext db,
    ProjectScope scope,
    IssueFacts issues,
    RollupService rollups,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : ITimeEntryService
{
    private const string Log = "time:log";
    private const string Approve = "time:approve";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<TimeOutcome<EntryView>> LogAsync(Guid userId, TimeEntryBody body, CancellationToken cancellationToken)
    {
        using var activity = TimeTelemetry.Source.StartActivity(TimeTelemetry.EntryLogSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        var outcome = await LogGatedAsync(userId, body, activity, cancellationToken);
        activity?.SetTag(TelemetryAttributes.Outcome, outcome switch
        {
            TimeOutcome<EntryView>.Written => "logged",
            TimeOutcome<EntryView>.Invalid => "invalid",
            TimeOutcome<EntryView>.Forbidden => "forbidden",
            TimeOutcome<EntryView>.Missing => "missing",
            TimeOutcome<EntryView>.Conflict => "locked",
            _ => throw new UnreachableException($"A log answered {outcome.GetType().Name}."),
        });
        return outcome;
    }

    /// <summary>
    /// A whole-body replacement: <c>time:log</c> for the caller's own entry, <c>time:approve</c> for anybody else's. It may move the
    /// entry between issues and days of its period, never out of the period.
    /// </summary>
    public Task<TimeOutcome<EntryView>> AmendAsync(
        Guid userId, Guid entryId, TimeEntryBody body, CancellationToken cancellationToken) =>
        OnEntryAsync<EntryView>(
            userId, entryId, (entry, period) => AmendOpenAsync(userId, entry, period, body, cancellationToken), cancellationToken);

    /// <summary>A hard delete; the rollup follows.</summary>
    public Task<TimeOutcome<Guid>> DeleteAsync(Guid userId, Guid entryId, CancellationToken cancellationToken) =>
        OnEntryAsync<Guid>(
            userId,
            entryId,
            async (entry, _) =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                db.Remove(entry);
                if (!await SaveAsync(cancellationToken))
                {
                    return new TimeOutcome<Guid>.Stale("time entry");
                }

                await rollups.RestateAsync(Touched(entry.SubjectId), cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new TimeOutcome<Guid>.Removed();
            },
            cancellationToken);

    /// <summary>
    /// The person's period for a date, created by the first read or write into it (016 D-a). Both ways in come here, so they
    /// cannot disagree about which period a date is in.
    /// </summary>
    public async Task<PeriodRow> PeriodForAsync(Guid personId, DateOnly on, CancellationToken cancellationToken)
    {
        var bounds = Periods.Containing(on);
        var query = db.Set<PeriodRow>().Where(period => period.PersonId == personId && period.StartsOn == bounds.StartsOn);
        if (await query.SingleOrDefaultAsync(cancellationToken) is { } found)
        {
            return found;
        }

        // ON CONFLICT, so that two first requests for one fortnight both get the row instead of one breaking uq_timesheet_period.
        var opened = PeriodRow.Open(ids.NewId(), CompanyId, personId, bounds, time.GetUtcNow());
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO timesheet_period (id, company_id, person_id, starts_on, ends_on, state, created_at, updated_at)
            VALUES ({opened.Id}, {opened.CompanyId}, {opened.PersonId}, {opened.StartsOn}, {opened.EndsOn}, {opened.State},
                    {opened.CreatedAt}, {opened.UpdatedAt})
            ON CONFLICT ON CONSTRAINT uq_timesheet_period DO NOTHING
            """,
            cancellationToken);
        return await query.SingleAsync(cancellationToken);
    }

    private async Task<TimeOutcome<EntryView>> LogGatedAsync(
        Guid userId, TimeEntryBody body, Activity? activity, CancellationToken cancellationToken)
    {
        var (edit, refusal) = TimeEntryEdit.Validate(body);
        if (edit is null)
        {
            return new TimeOutcome<EntryView>.Invalid(refusal!.Value.Field, refusal.Value.Message);
        }

        if (edit.IssueKey is null)
        {
            return await scope.HoldsAnywhereAsync(userId, Log, cancellationToken)
                ? await WriteAsync(userId, edit, null, cancellationToken)
                : new TimeOutcome<EntryView>.Forbidden();
        }

        if (await issues.ByKeyAsync(edit.IssueKey, cancellationToken) is not { } subject)
        {
            return new TimeOutcome<EntryView>.Missing();
        }

        activity?.SetTag(TelemetryAttributes.ProjectId, subject.ProjectId);
        return await scope.GateAsync(userId, subject.ProjectId, Log, cancellationToken) switch
        {
            ProjectScope.Gate.Unreachable => new TimeOutcome<EntryView>.Missing(),
            ProjectScope.Gate.Denied => new TimeOutcome<EntryView>.Forbidden(),
            _ when !await TracksTimeAsync(subject.ProjectId, cancellationToken) => new TimeOutcome<EntryView>.Invalid(
                "issueKey",
                $"Time tracking is off on {subject.ProjectName}. Turn it on in the project's settings before logging hours "
                + "against its issues — nothing already recorded was deleted when it was turned off."),
            _ => await WriteAsync(userId, edit, subject, cancellationToken),
        };
    }

    private async Task<TimeOutcome<EntryView>> WriteAsync(
        Guid userId, TimeEntryEdit edit, IssueSubject? subject, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var period = await PeriodForAsync(userId, edit.SpentOn, cancellationToken);
        if (!period.IsEditable())
        {
            return Locked<EntryView>(period);
        }

        var entry = EntryRow.Log(ids.NewId(), CompanyId, period.Id, userId, edit, subject, time.GetUtcNow());
        db.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        await rollups.RestateAsync(Touched(entry.SubjectId), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        TimeTelemetry.EntriesLogged.Add(1, new KeyValuePair<string, object?>("subject_type", SubjectTag(edit.SubjectType)));
        return new TimeOutcome<EntryView>.Written(TimesheetViews.EntryOf(entry, subject, editable: true));
    }

    private async Task<TimeOutcome<EntryView>> AmendOpenAsync(
        Guid userId, EntryRow entry, PeriodRow period, TimeEntryBody body, CancellationToken cancellationToken)
    {
        var (edit, refusal) = TimeEntryEdit.Validate(body);
        if (edit is null)
        {
            return new TimeOutcome<EntryView>.Invalid(refusal!.Value.Field, refusal.Value.Message);
        }

        // Moving the row into another fortnight would defeat that fortnight's lock from outside it.
        if (Periods.Containing(edit.SpentOn) != new PeriodBounds(period.StartsOn, period.EndsOn))
        {
            return new TimeOutcome<EntryView>.Invalid(
                "spentOn",
                "That date is in a different period. Delete this entry and log it again on the day it belongs to — a period is "
                + "approved whole, so an hour cannot move between two of them.");
        }

        IssueSubject? subject = null;
        if (edit.IssueKey is { } issueKey)
        {
            subject = await issues.ByKeyAsync(issueKey, cancellationToken);
            if (subject is null)
            {
                return new TimeOutcome<EntryView>.Invalid("issueKey", $"No issue in this company has the key {issueKey}.");
            }

            if (await scope.GateAsync(userId, subject.ProjectId, Log, cancellationToken) != ProjectScope.Gate.Allowed)
            {
                return new TimeOutcome<EntryView>.Invalid(
                    "issueKey",
                    "You cannot log time against that project. An amend can move an entry between issues, but not onto a project "
                    + "you have no time:log grant on.");
            }
        }

        var previous = entry.SubjectId;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        entry.Amend(edit, subject, userId, time.GetUtcNow());
        if (!await SaveAsync(cancellationToken))
        {
            return new TimeOutcome<EntryView>.Stale("time entry");
        }

        await rollups.RestateAsync(Touched(previous, entry.SubjectId), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new TimeOutcome<EntryView>.Written(TimesheetViews.EntryOf(entry, subject, editable: true));
    }

    /// <summary>
    /// Runs <paramref name="write"/> on an entry the caller may write whose period is open: against the entry's own project where
    /// it has one, else against any project, since a meeting belongs to a person.
    /// </summary>
    private async Task<TimeOutcome<T>> OnEntryAsync<T>(
        Guid userId,
        Guid entryId,
        Func<EntryRow, PeriodRow, Task<TimeOutcome<T>>> write,
        CancellationToken cancellationToken)
    {
        if (await db.Set<EntryRow>().SingleOrDefaultAsync(row => row.Id == entryId, cancellationToken) is not { } entry)
        {
            return new TimeOutcome<T>.Missing();
        }

        var needed = entry.PersonId == userId ? Log : Approve;
        if (entry.ProjectId is { } projectId)
        {
            var gate = await scope.GateAsync(userId, projectId, needed, cancellationToken);
            if (gate != ProjectScope.Gate.Allowed)
            {
                return gate == ProjectScope.Gate.Unreachable ? new TimeOutcome<T>.Missing() : new TimeOutcome<T>.Forbidden();
            }
        }
        else if (!await scope.HoldsAnywhereAsync(userId, needed, cancellationToken))
        {
            return new TimeOutcome<T>.Forbidden();
        }

        var period = await db.Set<PeriodRow>().AsNoTracking()
            .SingleAsync(row => row.Id == entry.PeriodId, cancellationToken);
        return period.IsEditable() ? await write(entry, period) : Locked<T>(period);
    }

    private static TimeOutcome<T>.Conflict Locked<T>(PeriodRow period) => new(
        "This period is closed",
        $"The fortnight this day falls in is {period.State}, so nothing in it can be changed. A rejected period is editable "
        + "again; an approved one is final.");

    /// <summary>Saves, or answers false when another writer took the entry's <c>lock_version</c> first.</summary>
    private async Task<bool> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private async Task<bool> TracksTimeAsync(Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<SettingsRow>()
            .Where(settings => settings.ProjectId == projectId)
            .Select(settings => (bool?)settings.TrackTime)
            .SingleOrDefaultAsync(cancellationToken)
        ?? SettingsRow.DefaultTrackTime;

    private static Guid[] Touched(params Guid?[] issueIds) => [.. issueIds.OfType<Guid>().Distinct()];

    private static string SubjectTag(TimeSubjectType subjectType) => subjectType switch
    {
        TimeSubjectType.ISSUE => "issue",
        TimeSubjectType.MEETING => "meeting",
        TimeSubjectType.LEAVE => "leave",
        TimeSubjectType.TRAINING => "training",
        TimeSubjectType.INTERNAL => "internal",
        _ => throw new UnreachableException($"Unknown subject type {subjectType}."),
    };
}
