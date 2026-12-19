using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in InvoiceLine.Behaviour.cs.
namespace Tcms.Billing.Persistence;

/// <summary>
/// WRITTEN ONCE, INSIDE THE ISSUE TRANSACTION, AND NEVER UPDATED. No lock_version, deliberately: optimistic locking guards a concurrent UPDATE and nothing updates these rows. That is what &quot;the lines lock on issue&quot; means here -- there is no operation that can change one, so the immutability is structural rather than a guard on the sixth handler somebody forgets.
/// </summary>
public sealed partial class InvoiceLine : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private InvoiceLine()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid InvoiceId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Scope { get; private set; }

    /// <summary>
    /// Kept beside applies_to for grouping and filtering, NOT for rendering. It is the copy that may go stale -- a deleted person, a renamed role -- while applies_to is the copy that may not. Nullable per scope, exactly as rate_card_entry&apos;s columns are, and NOT shape-constrained here: these rows are written by one transaction from an entry that already passed ck_rate_card_entry_shape, so a second copy of that constraint would guard nothing.
    /// </summary>
    public Guid? PersonId { get; private set; }

    public Guid? RoleId { get; private set; }

    public string AppliesTo { get; private set; }

    public decimal Hours { get; private set; }

    /// <summary>
    /// THE RATE AS APPLIED, AS A NUMBER -- not a reference into rate_card_entry. A card edited next month must not reprice an invoice sent last month, and a reference resolved at read time would do exactly that. applies_to is the RESOLVED label (&quot;Mira Sund&quot;, &quot;Test Lead&quot;) for the same reason: the row must still read correctly after the person leaves and the role is renamed.
    /// </summary>
    public decimal RateApplied { get; private set; }

    /// <summary>
    /// STORED, not derived as hours * rate_applied. A line total is what was SENT to the client, to the cent they may already have paid -- not a product two readers can round two ways.
    /// </summary>
    public decimal Amount { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
