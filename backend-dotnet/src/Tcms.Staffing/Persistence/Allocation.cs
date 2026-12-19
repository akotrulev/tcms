using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Allocation.Behaviour.cs.
namespace Tcms.Staffing.Persistence;

/// <summary>
/// A percentage of one person&apos;s capacity on one project over a date range. The percentage is of THEIR capacity, not of a notional 40h week: 50% of a 20h contract is 10 hours.
/// </summary>
public sealed partial class Allocation : ICompanyOwned
{
    private Allocation()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid PersonId { get; private set; }

    /// <summary>
    /// Whole percent, 1..100. Over-allocation is the sum of overlapping percentages ON A DAY (017 D-e) — a monthly sum would flag two consecutive half-month allocations at 200%.
    /// </summary>
    public short Percent { get; private set; }

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public string? Note { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }
}
