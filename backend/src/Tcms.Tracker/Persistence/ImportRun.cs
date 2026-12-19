using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ImportRun.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One migration off Jira or Azure DevOps, in flight or finished. It OUTLIVES ITS SOURCE: the point of storing the mapping and the people rather than re-deriving them is that a year later the Jira site is gone, its statuses were renamed here, and the report still has to say what happened. Reports are kept indefinitely (settings-import.html).
/// </summary>
public sealed partial class ImportRun : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ImportRun()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Provider { get; private set; }

    /// <summary>
    /// The site, for the record. THERE IS NO TOKEN COLUMN — see this file&apos;s header. The credential is entered per run and written nowhere, which is what import-connect.html&apos;s &quot;not stored afterwards&quot; promises.
    /// </summary>
    public string SiteUrl { get; private set; }

    public string? AccountEmail { get; private set; }

    public string SourceProjectKey { get; private set; }

    /// <summary>
    /// RUNNING -&gt; COMPLETED | FAILED, forwards only. A re-request is a new row, so the record of what was asked for and what it produced stays one request per row — report_job&apos;s state machine and its argument. A row stuck RUNNING past tcms.tracker.imports.run-timeout is moved to FAILED by ImportReaper, because a spinner with no end and no error is what the ReportJobRunner reaper was added to stop.
    /// </summary>
    public string Status { get; private set; }

    public int IssuesImported { get; private set; }

    public int ReleasesCreated { get; private set; }

    public int CommentsImported { get; private set; }

    public int LabelsCreated { get; private set; }

    public int DroppedValueCount { get; private set; }

    public bool LabelPerSprint { get; private set; }

    /// <summary>
    /// FALSE means issue.rank came from the BEFORE INSERT trigger — max(rank) + 1024 in insert order, WHICH IS AN ORDERING NOBODY CHOSE. The report says so rather than letting the backlog read as imported (plan 014 D-i).
    /// </summary>
    public bool BacklogOrderPreserved { get; private set; }

    /// <summary>
    /// The mapping AS APPLIED, each entry carrying the target status&apos;s name and kind captured at the time. JSONB and not a table with an FK, for the reason the people column shares: a status is removable through the workflow screen, so an FK would either cascade the report away or block the removal — and the report&apos;s whole promise is that it outlives what it names. Read whole by one screen, joined to by nothing.
    /// </summary>
    public string StatusMapping { get; private set; }

    /// <summary>
    /// Source author -&gt; matched user, or unmatched. Same argument as status_mapping: a user can be deactivated, and the name is what the report has to be able to say.
    /// </summary>
    public string People { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTime StartedAt { get; private set; }

    public Guid? StartedBy { get; private set; }

    public DateTime? FinishedAt { get; private set; }

    public string? CreatedIdempotencyKey { get; private set; }
}
