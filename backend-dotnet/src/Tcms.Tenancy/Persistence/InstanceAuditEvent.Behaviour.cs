namespace Tcms.Tenancy.Persistence;

public sealed partial class InstanceAuditEvent
{
    /// <summary>One row of the operator trail — the Java <c>InstanceAuditEvent.record</c>.</summary>
    /// <param name="actorUserId">Null for an unattended run: an invented actor would be indistinguishable from a real one.</param>
    /// <param name="changes">A JSON document of what was done. Never a secret or an activation link.</param>
    public static InstanceAuditEvent Record(
        Guid id, Guid? actorUserId, string action, Guid? companyId, string targetType, string changes, DateTimeOffset now) =>
        new()
        {
            Id = id,
            ActorUserId = actorUserId,
            Action = action,
            CompanyId = companyId,
            TargetType = targetType,
            Changes = changes,
            OccurredAt = now.UtcDateTime,
        };
}
