using Tcms.Http.Contract;

namespace Tcms.Time.Persistence;

/// <summary>
/// The Java <c>TimesheetPeriod</c>'s factory and its moves. A move bumps <c>lock_version</c>; the note survives a re-submission
/// and a withdrawn rejection, since it is the only record of why a fortnight came back.
/// </summary>
public sealed partial class TimesheetPeriod
{
    internal static TimesheetPeriod Open(Guid id, Guid companyId, Guid personId, PeriodBounds bounds, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            PersonId = personId,
            StartsOn = bounds.StartsOn,
            EndsOn = bounds.EndsOn,
            State = nameof(TimesheetState.OPEN),
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        };

    /// <summary>
    /// Whether entries may be written into the period: <c>REJECTED</c> is editable without returning to <c>OPEN</c>.
    /// </summary>
    internal bool IsEditable() => State is nameof(TimesheetState.OPEN) or nameof(TimesheetState.REJECTED);

    internal void Submit(DateTimeOffset now)
    {
        SubmittedAt = now.UtcDateTime;
        MoveTo(TimesheetState.SUBMITTED, null, null, now);
    }

    internal void Approve(Guid by, DateTimeOffset now) => MoveTo(TimesheetState.APPROVED, by, now.UtcDateTime, now);

    /// <param name="note">Required: <c>ck_timesheet_period_note</c> refuses a rejected row without one.</param>
    internal void Reject(Guid by, string note, DateTimeOffset now)
    {
        DecisionNote = note;
        MoveTo(TimesheetState.REJECTED, by, now.UtcDateTime, now);
    }

    internal void WithdrawRejection(DateTimeOffset now) => MoveTo(TimesheetState.SUBMITTED, null, null, now);

    private void MoveTo(TimesheetState state, Guid? decidedBy, DateTime? decidedAt, DateTimeOffset now)
    {
        State = state.ToString();
        DecidedBy = decidedBy;
        DecidedAt = decidedAt;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}
