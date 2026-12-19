using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using PeriodRow = Tcms.Time.Persistence.TimesheetPeriod;
using PeriodView = Tcms.Http.Contract.TimesheetPeriod;

namespace Tcms.Time;

/// <summary>
/// A person's fortnight and the queue it is approved from — the Java <c>TimesheetService</c>. A period spans projects, so an
/// approver of any project it names approves the whole of it (016 D-i). A Test Lead holds no <c>time:approve</c> (016 D-f).
/// </summary>
internal sealed class TimesheetService(
    TcmsDbContext db,
    ProjectScope scope,
    TimeEntryService entries,
    TimesheetViews views,
    RollupService rollups,
    ICompanyContext companyContext,
    TimeProvider time) : ITimesheetService
{
    private const string Log = "time:log";
    private const string Read = "time:read";
    private const string Approve = "time:approve";
    private const int DefaultPeriods = 6;
    private const int MaxPeriods = 24;

    /// <summary>
    /// The caller's own period for a date, always: a person parameter would let a key every role holds read somebody else's
    /// timesheet. A read that may create the row, since its id is what Submit posts to.
    /// </summary>
    public async Task<TimeOutcome<PeriodView>> CurrentAsync(Guid userId, DateOnly? on, CancellationToken cancellationToken)
    {
        if (!await scope.HoldsAnywhereAsync(userId, Log, cancellationToken))
        {
            return new TimeOutcome<PeriodView>.Forbidden();
        }

        var period = await entries.PeriodForAsync(userId, on ?? Today(), cancellationToken);
        return new TimeOutcome<PeriodView>.Written(await views.OfAsync(period, cancellationToken));
    }

    /// <summary>The caller's own, newest first.</summary>
    public async Task<TimeOutcome<IReadOnlyList<PeriodView>>> ListAsync(
        Guid userId, int? limit, CancellationToken cancellationToken)
    {
        if (!await scope.HoldsAnywhereAsync(userId, Log, cancellationToken))
        {
            return new TimeOutcome<IReadOnlyList<PeriodView>>.Forbidden();
        }

        var periods = await db.Set<PeriodRow>().AsNoTracking()
            .Where(period => period.PersonId == userId)
            .OrderByDescending(period => period.StartsOn)
            .Take(Wanted(limit))
            .ToListAsync(cancellationToken);
        var found = await views.OfAsync(periods, cancellationToken);
        return new TimeOutcome<IReadOnlyList<PeriodView>>.Written([.. found.Select(period => period.View)]);
    }

    /// <summary><c>time:log</c> for the caller's own period, <c>time:read</c> for anybody else's.</summary>
    public async Task<TimeOutcome<PeriodView>> ReadAsync(Guid userId, Guid periodId, CancellationToken cancellationToken)
    {
        if (await db.Set<PeriodRow>().AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == periodId, cancellationToken) is not { } period)
        {
            return new TimeOutcome<PeriodView>.Missing();
        }

        return await scope.HoldsAnywhereAsync(userId, period.PersonId == userId ? Log : Read, cancellationToken)
            ? new TimeOutcome<PeriodView>.Written(await views.OfAsync(period, cancellationToken))
            : new TimeOutcome<PeriodView>.Forbidden();
    }

    /// <summary>The caller's own period only: submitting is logging, one step later (016 D-e).</summary>
    public async Task<TimeOutcome<PeriodView>> SubmitAsync(Guid userId, Guid periodId, CancellationToken cancellationToken)
    {
        if (await FindAsync(periodId, cancellationToken) is not { } period)
        {
            return new TimeOutcome<PeriodView>.Missing();
        }

        if (period.PersonId != userId || !await scope.HoldsAnywhereAsync(userId, Log, cancellationToken))
        {
            return new TimeOutcome<PeriodView>.Forbidden();
        }

        if (!period.IsEditable())
        {
            return WrongState("Already submitted", period);
        }

        period.Submit(time.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new TimeOutcome<PeriodView>.Stale("timesheet");
        }

        return new TimeOutcome<PeriodView>.Written(await views.OfAsync(period, cancellationToken));
    }

    /// <summary>
    /// One row per person for one fortnight, open ones included: whether anything may be done with one is the client's to show.
    /// </summary>
    public async Task<TimeOutcome<IReadOnlyList<TimesheetQueueEntry>>> QueueAsync(
        Guid userId, DateOnly? on, CancellationToken cancellationToken)
    {
        var approvable = await scope.GrantingAsync(userId, Approve, cancellationToken);
        if (approvable.Count == 0)
        {
            return new TimeOutcome<IReadOnlyList<TimesheetQueueEntry>>.Forbidden();
        }

        var startsOn = Periods.Containing(on ?? Today()).StartsOn;
        var fortnight = await db.Set<PeriodRow>().AsNoTracking()
            .Where(period => period.StartsOn == startsOn)
            .OrderBy(period => period.CreatedAt).ThenBy(period => period.Id)
            .ToListAsync(cancellationToken);
        var found = await views.OfAsync(fortnight, cancellationToken);
        return new TimeOutcome<IReadOnlyList<TimesheetQueueEntry>>.Written(
        [
            .. found
                .Where(period => TimesheetRules.IsApprovableBy(period.Entries.Select(entry => entry.ProjectId), approvable))
                .Select(period => new TimesheetQueueEntry(
                    period.View,
                    TimesheetRules.Totals(period.Entries.Select(entry => (entry.ProjectId, entry.Hours)), approvable))),
        ]);
    }

    public async Task<TimeOutcome<PeriodView>> DecideAsync(
        Guid userId, Guid periodId, TimesheetDecisionBody body, CancellationToken cancellationToken)
    {
        using var activity = TimeTelemetry.Source.StartActivity(TimeTelemetry.TimesheetDecideSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        var outcome = await DecideGatedAsync(userId, periodId, body, cancellationToken);
        activity?.SetTag(TelemetryAttributes.Outcome, outcome switch
        {
            TimeOutcome<PeriodView>.Written => "decided",
            TimeOutcome<PeriodView>.Invalid => "invalid",
            TimeOutcome<PeriodView>.Forbidden => "forbidden",
            TimeOutcome<PeriodView>.Missing => "missing",
            TimeOutcome<PeriodView>.Conflict => "wrong_state",
            TimeOutcome<PeriodView>.Stale => "stale",
            _ => throw new UnreachableException($"A decision answered {outcome.GetType().Name}."),
        });
        return outcome;
    }

    internal static int Wanted(int? limit) => limit is { } asked ? Math.Clamp(asked, 1, MaxPeriods) : DefaultPeriods;

    private async Task<TimeOutcome<PeriodView>> DecideGatedAsync(
        Guid userId, Guid periodId, TimesheetDecisionBody body, CancellationToken cancellationToken)
    {
        if (await FindAsync(periodId, cancellationToken) is not { } period)
        {
            return new TimeOutcome<PeriodView>.Missing();
        }

        var named = await db.Set<Persistence.TimeEntry>()
            .Where(entry => entry.PeriodId == periodId)
            .Select(entry => new { entry.ProjectId, entry.SubjectId })
            .ToListAsync(cancellationToken);
        var approvable = await scope.GrantingAsync(userId, Approve, cancellationToken);
        if (approvable.Count == 0 || !TimesheetRules.IsApprovableBy(named.Select(entry => entry.ProjectId), approvable))
        {
            return new TimeOutcome<PeriodView>.Forbidden();
        }

        var now = time.GetUtcNow();
        string? decision = null;
        switch (DecisionMove.Of(body, period.State))
        {
            case DecisionMove.Invalid invalid:
                return new TimeOutcome<PeriodView>.Invalid(invalid.Field, invalid.Message);
            case DecisionMove.WrongState:
                return WrongState("That decision does not apply here", period);
            case DecisionMove.Approve:
                period.Approve(userId, now);
                decision = "approved";
                break;
            case DecisionMove.Reject reject:
                period.Reject(userId, reject.Note, now);
                decision = "rejected";
                break;
            case DecisionMove.Withdraw:
                period.WithdrawRejection(now);
                break;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new TimeOutcome<PeriodView>.Stale("timesheet");
        }

        // Every issue the period names moves between pending and approved, and the panel is right once this answers.
        await rollups.RestateAsync([.. named.Select(entry => entry.SubjectId).OfType<Guid>().Distinct()], cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (decision is not null)
        {
            TimeTelemetry.TimesheetsDecided.Add(1, new KeyValuePair<string, object?>("decision", decision));
        }

        return new TimeOutcome<PeriodView>.Written(await views.OfAsync(period, cancellationToken));
    }

    private static TimeOutcome<PeriodView>.Conflict WrongState(string title, PeriodRow period) => new(
        title,
        $"This period is {period.State}. Reload it to see where it stands — somebody may have acted on it since this screen was "
        + "opened.");

    private Task<PeriodRow?> FindAsync(Guid periodId, CancellationToken cancellationToken) =>
        db.Set<PeriodRow>().SingleOrDefaultAsync(period => period.Id == periodId, cancellationToken);

    /// <summary>The instance's day, in UTC.</summary>
    private DateOnly Today() => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
}
