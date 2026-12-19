using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TimesheetPeriod.Behaviour.cs.
namespace Tcms.Time.Persistence;

/// <summary>
/// One person&apos;s half-month of time (016 D-a). SPANS PROJECTS deliberately — a period is a person&apos;s fortnight, not a project&apos;s, which is why 016 D-i has to say who may approve one.
/// </summary>
public sealed partial class TimesheetPeriod : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TimesheetPeriod()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid PersonId { get; private set; }

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public string State { get; private set; }

    public DateTime? SubmittedAt { get; private set; }

    public DateTime? DecidedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    /// <summary>
    /// The rejector&apos;s note. NOT cleared when the period is re-submitted: the engineer needs to see what they were asked to fix while they fix it, and the history of why a fortnight moved twice is worth more than a tidy row. ck_timesheet_period_note makes a silent rejection impossible.
    /// </summary>
    public string? DecisionNote { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public long LockVersion { get; private set; }
}
