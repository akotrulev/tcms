using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReleaseCheck.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One verdict on an issue of a cut release, or one smoke test of it, recorded by a person or by finishing a run (plans 043 and 045). A row is added, never edited: the one with the newest id is the current one.
/// </summary>
public sealed partial class ReleaseCheck : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ReleaseCheck()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ReleaseId { get; private set; }

    /// <summary>
    /// The issue the verdict is on, or NULL for the release&apos;s smoke test.
    /// </summary>
    public Guid? IssueId { get; private set; }

    /// <summary>
    /// PASS, FAIL, NOT_TESTED or CLEARED; a smoke test is PASS or FAIL.
    /// </summary>
    public string Result { get; private set; }

    /// <summary>
    /// SCREEN, API_ONLY or EVIDENCE: what was looked at. Set exactly for the PASS or FAIL of an issue.
    /// </summary>
    public string? Checked { get; private set; }

    public string? Note { get; private set; }

    /// <summary>
    /// The issue.status_entered_at a FAIL gave the issue when it moved it, or NULL when it moved nothing.
    /// </summary>
    public DateTime? MovedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    /// <summary>
    /// The runbook_run the verdict names, or NULL.
    /// </summary>
    public Guid? RunId { get; private set; }

    /// <summary>
    /// Finishing that run recorded the verdict, rather than a person who named the run.
    /// </summary>
    public bool ByRun { get; private set; }

    /// <summary>
    /// The release_finding the verdict was recorded from, or NULL.
    /// </summary>
    public Guid? FindingId { get; private set; }
}
