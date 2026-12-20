using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TrackerIssueCreation.Behaviour.cs.
namespace Tcms.Integration.Persistence;

/// <summary>
/// Every attempt to create an issue in somebody else&apos;s tracker — written PENDING before the call and completed after, mirroring notification_delivery. DIAGNOSTIC, NOT RECOVERY: recovery is the outbox handler&apos;s job (004, The creation seam). It is how you find the orphan an event could not name — an issue that exists in Jira for an execution the payload got wrong.
/// </summary>
public sealed partial class TrackerIssueCreation : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TrackerIssueCreation()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// The binding used. ON DELETE SET NULL rather than CASCADE: unbinding a project must not destroy the record that an issue was filed through it (D18&apos;s reasoning, applied to the ledger).
    /// </summary>
    public Guid? BindingId { get; private set; }

    /// <summary>
    /// WHO FILED IT. Recorded because under D2 that is a real question with a real answer — the issue was created with this person&apos;s credential, so the tracker&apos;s own reporter is them — and the tracker&apos;s answer is only visible to people who can read that tracker.
    /// </summary>
    public Guid UserId { get; private set; }

    public Guid? ExecutionId { get; private set; }

    public string Status { get; private set; }

    public string Provider { get; private set; }

    public string? ExternalId { get; private set; }

    public string? ExternalKey { get; private set; }

    public string? Url { get; private set; }

    /// <summary>
    /// What the tracker said, redacted through SecretRedaction before it is stored. The natural failure message quotes the URL that was posted to, and for a credential-bearing call that is the one string this column must never hold.
    /// </summary>
    public string? Error { get; private set; }

    /// <summary>
    /// The request&apos;s Idempotency-Key, or NULL when none was sent. Opaque, write-once, never read as data — as on test_case, doc_page, artifact and report_job. A replayed key answers 200 with the issue THIS row records rather than filing a second one, which is the failure people actually hit: a double-clicked &quot;File defect&quot;.
    /// </summary>
    public string? IdempotencyKey { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? CompletedAt { get; private set; }
}
