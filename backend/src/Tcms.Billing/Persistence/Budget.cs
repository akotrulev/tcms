using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Budget.Behaviour.cs.
namespace Tcms.Billing.Persistence;

/// <summary>
/// A ceiling in HOURS or in MONEY, one per project. What a Project Manager reads off it is a PERCENTAGE and, for an hours budget, the hours -- never an amount and never a currency (019 D-h): /projects/{id}/budget-burn is gated on project:read and its schema has no money member at all. project-overview.html&apos;s panel hint reads &quot;hours, no rates&quot; and its copy reads &quot;What an hour costs is Finance&apos;s, and is not on this page.&quot;
/// </summary>
public sealed partial class Budget : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Budget()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Basis { get; private set; }

    /// <summary>
    /// HOURS when basis = &apos;HOURS&apos;, money when basis = &apos;MONEY&apos; -- one column and not two, because a budget has exactly one ceiling and a second nullable column would allow a row with both set and no way to say which one is the ceiling.
    /// </summary>
    public decimal Amount { get; private set; }

    /// <summary>
    /// NULL unless basis = &apos;MONEY&apos;, enforced by ck_budget_shape rather than by the service. Same device as ck_time_entry_subject_shape (V9) and ck_rate_card_entry_shape above: a shape the database holds is one the application cannot drift from. A HOURS budget carrying a currency would read two different ways to two correct readers.
    /// </summary>
    public string? Currency { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }
}
