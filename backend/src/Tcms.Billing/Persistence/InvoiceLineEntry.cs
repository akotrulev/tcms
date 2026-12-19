using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in InvoiceLineEntry.Behaviour.cs.
namespace Tcms.Billing.Persistence;

/// <summary>
/// THE SEVENTH TABLE, WHICH PLAN 009 DID NOT NAME, and story M2 requires: &quot;the time entries show which invoice they are on&quot;. NO FOREIGN KEY ON time_entry_id, and that is the module rule rather than an omission -- billing may not write a column on time_entry and may not import time, so the reference is polymorphic exactly as attachment.owner_id, doc_link.source_id, issue_link.target_id and time_entry.subject_id are (scope §3, ERD §0.1). The cost is the one that pattern always pays: referential integrity is enforced in application code, and a deleted entry can orphan a row here. It is bounded by the row being a SNAPSHOT -- hours, person, subject and approval are copied, not joined -- so an orphan still renders correctly on an invoice sent last quarter.
/// </summary>
public sealed partial class InvoiceLineEntry : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private InvoiceLineEntry()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid InvoiceLineId { get; private set; }

    /// <summary>
    /// NO FOREIGN KEY, deliberately -- see the table comment. RLS still holds on both sides (company_id is NOT NULL and policed here and on time_entry), so an orphan is a DANGLING row, never a cross-client one. That is the same guarantee ERD §0.1 states for the other five polymorphic columns, and the same mitigation applies: soft delete upstream, plus the consistency check.
    /// </summary>
    public Guid TimeEntryId { get; private set; }

    public DateOnly SpentOn { get; private set; }

    public decimal Hours { get; private set; }

    public string PersonName { get; private set; }

    /// <summary>
    /// The issue&apos;s display key and title, copied. Nullable because only subject_type = &apos;ISSUE&apos; entries are priceable at all (019 D-e) and a future kind might carry neither -- V9&apos;s ck_time_entry_subject_shape makes project_id NULL for MEETING, LEAVE, TRAINING and INTERNAL, so four of the five kinds have no project, therefore no client, therefore no rate card, and can never reach this table.
    /// </summary>
    public string? SubjectKey { get; private set; }

    public string? SubjectTitle { get; private set; }

    public DateTime ApprovedAt { get; private set; }

    /// <summary>
    /// WHO DECIDED THAT PERSON&apos;S PERIOD -- not who approved this project&apos;s hours, and the difference is 019 D-f. A period is per person per fortnight and SPANS PROJECTS (016 D-i) while time:approve is a PROJECT-scope grant, so approving one approves entries against projects the approver cannot see. &quot;These hours were approved&quot; is a claim the data supports. &quot;Somebody with authority over this project approved them&quot; is NOT, and no column here makes it. A NAME rather than a user id, because it is a snapshot: the invoice must read correctly after the approver leaves.
    /// </summary>
    public string ApprovedBy { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
