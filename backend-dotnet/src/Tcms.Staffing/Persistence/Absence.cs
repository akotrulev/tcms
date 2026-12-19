using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Absence.Behaviour.cs.
namespace Tcms.Staffing.Persistence;

/// <summary>
/// Days somebody is away. HOLIDAY is how a public holiday is recorded — there is no holiday calendar (017 D-c), and a per-person row is what actually zeroes capacity.
/// </summary>
public sealed partial class Absence : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Absence()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid PersonId { get; private set; }

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public string Kind { get; private set; }

    /// <summary>
    /// 017 D-d — the share of each day in the range that is absent. 1.00 whole, 0.50 the half day member.html shows. Not a boolean, so a half day is not a second table.
    /// </summary>
    public decimal DayFraction { get; private set; }

    public string? Note { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public long LockVersion { get; private set; }
}
