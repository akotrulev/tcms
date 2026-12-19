namespace Tcms.Tenancy.Persistence;

public sealed partial class AuditEvent
{
    /// <summary>
    /// One audit row — the Java <c>AuditEvent.record</c>. <paramref name="companyId"/> is the open company (never a
    /// request value); <paramref name="actorTokenId"/> is the API token the act came through, when it came through one.
    /// </summary>
    /// <param name="changes">A JSON document of what changed. Never a secret, nor a placeholder for one: the company's
    /// own administrators read this table.</param>
    public static AuditEvent Record(
        Guid id,
        Guid companyId,
        Guid? projectId,
        Guid? actorUserId,
        Guid? actorTokenId,
        string action,
        string targetType,
        IReadOnlyList<Guid> targetIds,
        string? changes,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            ActorUserId = actorUserId,
            ActorTokenId = actorTokenId,
            Action = action,
            TargetType = targetType,
            TargetIds = targetIds,
            Changes = changes,
            OccurredAt = now.UtcDateTime,
        };

    /// <summary>Marks this row as one of the rows a single bulk act wrote, which share <paramref name="bulkOperationId"/>.</summary>
    public AuditEvent PartOf(Guid bulkOperationId)
    {
        BulkOperationId = bulkOperationId;
        return this;
    }
}
