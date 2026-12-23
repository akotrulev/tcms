using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RunbookRun.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One run of a runbook on one area or part of a cut release (plan 045).
/// </summary>
public sealed partial class RunbookRun : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private RunbookRun()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid ReleaseId { get; private set; }

    /// <summary>
    /// The area of the part that was run, as in release_area; NULL is &quot;No area&quot;.
    /// </summary>
    public Guid? AreaId { get; private set; }

    public short Part { get; private set; }

    /// <summary>
    /// The run&apos;s number within its release, area and part, from 1.
    /// </summary>
    public int Number { get; private set; }

    /// <summary>
    /// RUNNING, FINISHED or ABANDONED.
    /// </summary>
    public string Status { get; private set; }

    public Guid StartedBy { get; private set; }

    /// <summary>
    /// The name of the connection that started it, or NULL for a signed-in session.
    /// </summary>
    public string? Assistant { get; private set; }

    public string Build { get; private set; }

    /// <summary>
    /// The name of the environment it ran on. No address is asked for.
    /// </summary>
    public string Environment { get; private set; }

    public DateTime StartedAt { get; private set; }

    public DateTime? FinishedAt { get; private set; }

    /// <summary>
    /// Where the run differed from the runbook, an array of {what, why}.
    /// </summary>
    public string Deviations { get; private set; }

    /// <summary>
    /// What stays changed on the environment, or NULL.
    /// </summary>
    public string? LeftBehind { get; private set; }
}
