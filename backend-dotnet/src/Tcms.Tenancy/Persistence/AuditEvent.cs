using System.Net;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in AuditEvent.Behaviour.cs.
namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Append-only, NEVER updated. Emitted from domain events so ingestion and scheduled jobs are audited identically to UI actions (plan §6j).
/// </summary>
public sealed partial class AuditEvent : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private AuditEvent()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid? ProjectId { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public Guid? ActorTokenId { get; private set; }

    public string Action { get; private set; }

    public string TargetType { get; private set; }

    /// <summary>
    /// An ARRAY so one event covers a bulk operation over 143 cases — the audit log reads &quot;Ana attached 2 conditions to 143 cases&quot;, not 143 lines (plan §6f).
    /// </summary>
    public IReadOnlyList<Guid> TargetIds { get; private set; }

    public string? Changes { get; private set; }

    public Guid? BulkOperationId { get; private set; }

    public IPAddress? Ip { get; private set; }

    public string? UserAgent { get; private set; }

    public string? RequestId { get; private set; }

    public DateTime OccurredAt { get; private set; }
}
