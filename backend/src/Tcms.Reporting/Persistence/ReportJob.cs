using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReportJob.Behaviour.cs.
namespace Tcms.Reporting.Persistence;

/// <summary>
/// A report generation request in flight (V27, plan §6e). The row the 202 names and the poller reads. It survives a restart, which is the whole reason it is a table and not an @Async dispatch. Nothing deletes rows here in v1 — see this migration&apos;s retention note.
/// </summary>
public sealed partial class ReportJob : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ReportJob()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// The saved definition this run came from, or NULL for an ad-hoc request. ON DELETE SET NULL, not CASCADE: deleting a saved report must not delete the history of what it produced.
    /// </summary>
    public Guid? DefinitionId { get; private set; }

    public string Type { get; private set; }

    /// <summary>
    /// The format ASKED FOR. The set is report_artifact&apos;s, deliberately — this constraint is about what the schema may legitimately hold, not about what the server currently renders. PDF is refused with a 400 at REQUEST time (there is no PDF renderer installed), in the service, where the message can say so; a client cannot tell an unsupported format from a broken server by watching a job go FAILED an hour later.
    /// </summary>
    public string Format { get; private set; }

    /// <summary>
    /// Includes the AGGREGATION POLICY, for report_definition.parameters&apos; reason (plan §6e): two teams reading &quot;94% pass&quot; otherwise mean entirely different things.
    /// </summary>
    public string Parameters { get; private set; }

    public string Status { get; private set; }

    /// <summary>
    /// The artifact in the REQUESTED format. Set last, after the bytes are in the store — see ReportJobRunner for why this ordering is the inverse of EvidenceService&apos;s.
    /// </summary>
    public Guid? ArtifactId { get; private set; }

    /// <summary>
    /// The same report as a JSON artifact, written for EVERY job (decision F). §6e: &quot;the on-screen report view consumes the same model via JSON, so what you see is what exports.&quot; A synchronous preview endpoint would be a second code path producing a second answer.
    /// </summary>
    public Guid? ModelArtifactId { get; private set; }

    public string? Error { get; private set; }

    /// <summary>
    /// Incremented on claim. There is no retry policy in v1 — a FAILED job is re-requested by the user, which is honest and costs one click. The column is here so a retry loop, when it arrives, does not need a migration to be observable.
    /// </summary>
    public int Attempts { get; private set; }

    /// <summary>
    /// Who asked. Nullable like every other actor column since §66: an offboarded account does not un-request a report.
    /// </summary>
    public Guid? RequestedBy { get; private set; }

    public DateTime RequestedAt { get; private set; }

    public DateTime? StartedAt { get; private set; }

    public DateTime? FinishedAt { get; private set; }

    /// <summary>
    /// The Idempotency-Key of the request that queued this job, or NULL when none was sent (V66, audit E2). Opaque, write-once, never read as data — as on test_case, test_plan, test_run, suite, doc_page, issue, ai_proposal and artifact. The work-item table was on that list until V4 retired it, and `issue` is where its column went. A replayed key answers 200 with THIS job rather than 202 with a second one, which matters more here than on a row: a report job refreshes execution_fact, computes, renders and writes two artifacts, so a duplicate is a second full pass rather than a second row.
    /// </summary>
    public string? CreatedIdempotencyKey { get; private set; }
}
