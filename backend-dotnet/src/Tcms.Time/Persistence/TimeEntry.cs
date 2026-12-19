using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TimeEntry.Behaviour.cs.
namespace Tcms.Time.Persistence;

/// <summary>
/// Hours, never points (009 D8) — the same unit a budget and an invoice use, which is the whole reason an estimate is expressible here. NO RATE COLUMN AND NO COST COLUMN, in this table or any other this module owns: what an hour is worth is M8&apos;s, gated on billing:* and ratecard:read, and a Test Engineer with time:log must be unable to reach it.
/// </summary>
public sealed partial class TimeEntry : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TimeEntry()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid PeriodId { get; private set; }

    public Guid PersonId { get; private set; }

    /// <summary>
    /// Five members (016 D-b). TEST_RUN is deliberately not one: timesheet-approvals.html displays a row logged against a test run, but timesheets.html — the only screen that CREATES an entry — cannot produce one, and a kind no person can make is a kind that does not exist. The two mockups disagree and the form wins. Adding it later is one member of this CHECK.
    /// </summary>
    public string SubjectType { get; private set; }

    /// <summary>
    /// NO FOREIGN KEY, and that is the module rule rather than an omission — see the table&apos;s block comment above. NULL for every non-ISSUE kind, enforced by ck_time_entry_subject_shape.
    /// </summary>
    public Guid? SubjectId { get; private set; }

    public Guid? ProjectId { get; private set; }

    public DateOnly SpentOn { get; private set; }

    public decimal Hours { get; private set; }

    public string? Note { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }
}
