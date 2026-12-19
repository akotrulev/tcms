using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Invoice.Behaviour.cs.
namespace Tcms.Billing.Persistence;

/// <summary>
/// A DRAFT IS A HEADER; AN ISSUED INVOICE IS A RECORD (019 D-c). While DRAFT this row carries the client, the period and nothing else -- no seq, no number, no total, and NOT ONE invoice_line. Its lines are computed on every read from the approved entries that exist NOW, which is what makes the invoice screen&apos;s &quot;approve them and this draft recalculates&quot; true with no recalculate endpoint. ck_invoice_issued is that decision written as a constraint: the two states have different shapes and the database holds the difference.
/// </summary>
public sealed partial class Invoice : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Invoice()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// NO cascade and no SET NULL, unlike rate_card.client_id. An issued invoice is the record of what was sent, and deleting the client must neither take it nor hollow it out -- DELETE /clients/{id} already answers 409 while a project references the client (018 D-k), and this refuses the same way from one table over.
    /// </summary>
    public Guid ClientId { get; private set; }

    /// <summary>
    /// THIS MODULE&apos;S OWN COUNTER (019 D-k), allocated as MAX(seq)+1 for the company inside the issue transaction with uq_invoice_seq as the arbiter and ONE retry. Gap-free numbering is not guaranteed and is not required -- key_sequence&apos;s own table comment says the same for display keys, for the same reason: a rolled-back transaction burns its number. The contract is uniqueness and immutability. key_sequence itself is NOT widened; see the header.
    /// </summary>
    public long? Seq { get; private set; }

    /// <summary>
    /// The rendered form, INV-&lt;issue year&gt;-&lt;seq zero-padded to 3&gt; (INV-2026-041), stored rather than derived on read because the YEAR is the year of ISSUE and re-deriving it would need the issued_at of a row somebody may later be reading beside a copy sent to the client. NULL while DRAFT -- uq_invoice_number tolerates that, since NULLs do not conflict in a Postgres unique.
    /// </summary>
    public string? Number { get; private set; }

    public DateOnly PeriodStart { get; private set; }

    public DateOnly PeriodEnd { get; private set; }

    public string Status { get; private set; }

    /// <summary>
    /// Copied from the client&apos;s rate card at draft time and frozen. An invoice whose client&apos;s card changed currency mid-period would otherwise carry lines in two.
    /// </summary>
    public string Currency { get; private set; }

    public int TermsDays { get; private set; }

    /// <summary>
    /// Written once at issue, as the sum of the lines then computed. NULL while DRAFT, and that is ck_invoice_issued&apos;s doing rather than an unfilled field: a draft&apos;s total is whatever the live computation says this second, and storing it would be the staleness D-c exists to remove.
    /// </summary>
    public decimal? TotalAmount { get; private set; }

    public Guid? BillToId { get; private set; }

    public DateTime? IssuedAt { get; private set; }

    public Guid? IssuedBy { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public long LockVersion { get; private set; }
}
