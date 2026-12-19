using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Expense.Behaviour.cs.
namespace Tcms.Billing.Persistence;

/// <summary>
/// RECORDED AND NEVER INVOICED (scope D24, 019 D-j). D24 admits exactly one line shape -- approved time at a rate-card rate -- and the invoice screen draws no expense row. This table exists because billing:expense is IN THE CATALOGUE, and a permission with no reachable endpoint is the unreachable-row defect §43 names. Its callers are the CLI and MCP verbs; NO MOCKUP DRAWS AN EXPENSES PANEL, so no screen is built, and that absence is a decision rather than an unfinished task. An AI assistant&apos;s usage is a cost and would be recorded here -- never as a line.
/// </summary>
public sealed partial class Expense : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Expense()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// A cost belongs to a project, never to a client directly -- the client is reached through project.client_id, which is nullable, so an INTERNAL project can carry expenses it can never carry invoices for. That asymmetry is the point: cost is recorded for work nobody bills.
    /// </summary>
    public Guid ProjectId { get; private set; }

    public DateOnly IncurredOn { get; private set; }

    public string Description { get; private set; }

    /// <summary>
    /// CHECK is &lt;&gt; 0, not &gt; 0. A credit note against a recorded cost is a negative expense; refusing it would push every correction into a DELETE that loses what was corrected.
    /// </summary>
    public decimal Amount { get; private set; }

    public string Currency { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }
}
