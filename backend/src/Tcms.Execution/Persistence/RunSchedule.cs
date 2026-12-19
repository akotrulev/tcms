using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RunSchedule.Behaviour.cs.
namespace Tcms.Execution.Persistence;

/// <summary>
/// A STANDING REQUEST for a run — what to ask for and when. The poller re-asks it and creates an ordinary test_run; nothing about execution changes. Deleting one destroys nothing that happened, because the runs it made outlive it.
/// </summary>
public sealed partial class RunSchedule : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private RunSchedule()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Name { get; private set; }

    /// <summary>
    /// A six-field Spring cron expression, parsed by CronSchedule and by nothing else. Validated at write time, so an expression this server cannot read is a 400 rather than a stored schedule that silently never fires.
    /// </summary>
    public string CronExpression { get; private set; }

    /// <summary>
    /// An IANA zone, validated with ZoneId.of at write time. Stored rather than defaulted in code because &quot;every weekday at 07:00&quot; is not a time without one, and a DST shift with nothing on the screen to explain it is the failure this column prevents.
    /// </summary>
    public string ZoneId { get; private set; }

    /// <summary>
    /// V61&apos;s document, unchanged — {planId, caseIds, suiteIds, tags}, normalised. NOT NULL here because a schedule that asked for nothing could only ever make empty runs. RE-RESOLVED on every fire: &quot;everything tagged smoke&quot; means today&apos;s smoke cases. Materialisation-once is untouched — it is a property of each run.
    /// </summary>
    public string ScopeRequest { get; private set; }

    public Guid? ConfigurationId { get; private set; }

    public Guid? AssigneeId { get; private set; }

    public bool Enabled { get; private set; }

    /// <summary>
    /// When the poller will next ask. Recomputed FROM THE MOMENT OF FIRING, never from a missed slot — there is no catch-up, by decision. NULL means the expression yields nothing further, which CronExpression can legitimately answer, and the screen says &quot;will not fire again&quot;.
    /// </summary>
    public DateTime? NextFireAt { get; private set; }

    public DateTime? LastFiredAt { get; private set; }

    public Guid? LastRunId { get; private set; }

    /// <summary>
    /// Why the last attempt produced no run — the owner lost the grant, the project was archived, the resolved scope was empty, the approval gate refused. NULL after a fire that made a run. Read by the settings screen: a schedule that silently stops is the failure mode of this whole feature.
    /// </summary>
    public string? LastFireError { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>
    /// The AUTHORITY, re-evaluated on every fire: the poller runs the create through this person&apos;s run:create grant, so a schedule outlives neither the grant nor the account. It is NOT the actor on what gets written — a fire&apos;s run row and audit row both carry a null actor, because nobody performed the act.
    /// </summary>
    public Guid CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }
}
