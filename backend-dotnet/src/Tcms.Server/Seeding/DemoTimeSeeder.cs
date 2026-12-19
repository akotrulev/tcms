using Tcms.Time;
using PeriodView = Tcms.Http.Contract.TimesheetPeriod;

namespace Tcms.Server.Seeding;

/// <summary>
/// The approved hours every invoice is made of, and on the drafting client a submitted fortnight nobody has decided, so both
/// exclusion buckets have something in them.
/// </summary>
/// <remarks>Logged as the lead and the engineer: a rate card prices the role a person holds on the project.</remarks>
public sealed class DemoTimeSeeder(ITimeEntryService entries, ITimesheetService timesheets, TimeProvider time)
{
    /// <remarks>
    /// The drafting client's card names a role and a person and no floor, so the administrator's hours are approved and priced by
    /// nothing. The third client's hours are the second fortnight: the engineer's first is already approved from the billed
    /// project, and would skip these.
    /// </remarks>
    /// <param name="slot">Which demo client the project belongs to.</param>
    public async Task HoursAsync(
        DemoCast cast, string? subject, int slot, DemoSeedReport report, CancellationToken cancellationToken)
    {
        if (subject is null)
        {
            report.Note("no issue to log an hour against, so no billable time was seeded");
            return;
        }

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var first = new DateOnly(today.Year, today.Month, 1);
        var lastMonth = first.AddMonths(-1).AddDays(9);
        var thisMonth = first.AddDays(2);
        var later = first.AddDays(19);

        if (slot == 0)
        {
            await ApprovedAsync(cast, cast.Lead, subject, lastMonth, 12, report, cancellationToken);
            await ApprovedAsync(cast, cast.Engineer, subject, lastMonth, 18, report, cancellationToken);
            await ApprovedAsync(cast, cast.Engineer, subject, thisMonth, 8, report, cancellationToken);
        }
        else if (slot == 1)
        {
            await ApprovedAsync(cast, cast.Lead, subject, thisMonth, 10, report, cancellationToken);
            await ApprovedAsync(cast, cast.AdminId, subject, thisMonth, 4, report, cancellationToken);
            await SubmittedAsync(cast.AdminId, subject, later, 5, report, cancellationToken);
        }
        else
        {
            await ApprovedAsync(cast, cast.Engineer, subject, later, 9, report, cancellationToken);
        }
    }

    private async Task ApprovedAsync(
        DemoCast cast,
        Guid personId,
        string subject,
        DateOnly on,
        double hours,
        DemoSeedReport report,
        CancellationToken cancellationToken)
    {
        if (await SubmittedAsync(personId, subject, on, hours, report, cancellationToken) is { } period
            && await timesheets.DecideAsync(cast.AdminId, period, new TimesheetDecisionBody("APPROVE", null), cancellationToken)
                is not TimeOutcome<PeriodView>.Written)
        {
            report.Note($"a demo timesheet could not be approved for {personId}");
        }
    }

    /// <summary>
    /// Logs and submits, or does nothing. The guard is the fortnight's own logged hours: <c>time</c> takes no idempotency key, and
    /// a second run would double every billing figure.
    /// </summary>
    /// <returns>The submitted period, or null when there was nothing to do or the write was refused.</returns>
    private async Task<Guid?> SubmittedAsync(
        Guid personId, string subject, DateOnly on, double hours, DemoSeedReport report, CancellationToken cancellationToken)
    {
        if (await timesheets.CurrentAsync(personId, on, cancellationToken) is not TimeOutcome<PeriodView>.Written before)
        {
            report.Note($"a demo timesheet period was unreadable for {personId}");
            return null;
        }

        if (before.Value.LoggedHours > 0)
        {
            return null;
        }

        await entries.LogAsync(personId, new TimeEntryBody("ISSUE", subject, on, hours, "Demo data"), cancellationToken);
        if (await timesheets.CurrentAsync(personId, on, cancellationToken) is not TimeOutcome<PeriodView>.Written after)
        {
            return null;
        }

        if (await timesheets.SubmitAsync(personId, after.Value.Id, cancellationToken) is not TimeOutcome<PeriodView>.Written)
        {
            report.Note($"a demo timesheet could not be submitted for {personId}");
            return null;
        }

        return after.Value.Id;
    }
}
