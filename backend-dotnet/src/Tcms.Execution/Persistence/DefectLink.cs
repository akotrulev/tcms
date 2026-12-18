using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in DefectLink.Behaviour.cs.
namespace Tcms.Execution.Persistence;

/// <summary>
/// Behind the IssueTracker port — no Jira-specific columns, so a GitHub/ADO adapter is additive.
/// </summary>
public sealed partial class DefectLink : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private DefectLink()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid? ExecutionId { get; private set; }

    /// <summary>
    /// Unused. Every reader is execution-scoped, so the pre-M4 writer fills execution_id alone rather than populating a column no query names; it is derivable through test_execution if a case-scoped read is ever owed.
    /// </summary>
    public Guid? CaseId { get; private set; }

    /// <summary>
    /// Which tracker the key belongs to, stated by whatever created the row. NO DEFAULT since V62: it was &apos;JIRA&apos;, which named a product the instance does not talk to. TWO WRITERS since V74 and the column tells them apart — EXTERNAL means a link a person typed, unverified by construction; a tracker&apos;s own name (JIRA_CLOUD, JIRA_DC, AZURE_DEVOPS) means the request named a tracker_binding and the server states the provider it ACTUALLY CALLED through the caller&apos;s credential. Free text, with no CHECK, deliberately (004 D9): a fourth tracker is an adapter and not a migration. A client may name a binding and may never name a provider.
    /// </summary>
    public string Provider { get; private set; }

    public string ExternalKey { get; private set; }

    /// <summary>
    /// Where the defect lives. NOT NULL since V62, closing a gap openapi.yaml never had: DefectLink.url has been a required property since M0 while the column was nullable, which nothing had violated only because the table had no writer.
    /// </summary>
    public string Url { get; private set; }

    /// <summary>
    /// The tracker&apos;s status as of the last sync, or NULL for a row that has never been synced — which is EVERY row, still, and is a TRUE answer rather than a missing one. Deliberately writerless, now for TWO reasons (V62 + V74 / 004 D14): there is no poller, because plan 004 deleted status sync-back outright; and under per-user credentials a status fetched with one person&apos;s token and written here would be served to people who cannot see the issue, which is the disclosure D15 exists to prevent. Confirmed by V74, not amended by it.
    /// </summary>
    public string? StatusCache { get; private set; }

    /// <summary>
    /// When the tracker was last asked about status_cache. Writerless, for that column&apos;s two reasons. ~~&quot;until M4&quot;~~ — V74 removes the deadline rather than meeting it: there is nothing planned that would write either column.
    /// </summary>
    public DateTime? SyncedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }
}
