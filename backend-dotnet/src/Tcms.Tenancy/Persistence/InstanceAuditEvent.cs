using System.Net;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in InstanceAuditEvent.Behaviour.cs.
namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Operator actions that span or target companies: provisioning, suspension, admin appointment, cross-client user-directory access. Deliberately separate from the per-company audit_event.
/// </summary>
public sealed partial class InstanceAuditEvent
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private InstanceAuditEvent()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public string Action { get; private set; }

    /// <summary>
    /// The company acted upon, where applicable. Operator access INTO a company is recorded in BOTH logs — here and in that company&apos;s own audit_event, flagged as instance-operator access. Because companies are separate clients, &quot;has anyone outside our team looked at this?&quot; must have a real answer (plan §6b, §6s).
    /// </summary>
    public Guid? CompanyId { get; private set; }

    public string? TargetType { get; private set; }

    public IReadOnlyList<Guid>? TargetIds { get; private set; }

    public string? Changes { get; private set; }

    public IPAddress? Ip { get; private set; }

    public string? UserAgent { get; private set; }

    public string? RequestId { get; private set; }

    public DateTime OccurredAt { get; private set; }
}
