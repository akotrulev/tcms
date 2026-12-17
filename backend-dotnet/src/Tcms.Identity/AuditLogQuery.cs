namespace Tcms.Identity;

/// <summary>
/// One read of the audit trail — the Java <c>AuditLogQuery</c>. A negative page reads as the first and a non-positive
/// size as the default; a size past the maximum is capped, never refused.
/// </summary>
public sealed record AuditLogQuery
{
    public const int MaxPageSize = 200;
    public const int DefaultPageSize = 50;

    public AuditLogQuery(
        Guid? projectId, Guid? actorUserId, string? action, DateTimeOffset? occurredAfter, DateTimeOffset? occurredBefore, int? page, int? size)
    {
        ProjectId = projectId;
        ActorUserId = actorUserId;
        Action = action;
        OccurredAfter = occurredAfter;
        OccurredBefore = occurredBefore;
        Page = Math.Max(page ?? 0, 0);
        Size = size is { } wanted && wanted > 0 ? Math.Min(wanted, MaxPageSize) : DefaultPageSize;
    }

    /// <summary>A filter on the company trail, never a scope: an unknown id matches nothing.</summary>
    public Guid? ProjectId { get; }

    public Guid? ActorUserId { get; }

    /// <summary>One exact dotted verb; never a prefix.</summary>
    public string? Action { get; }

    /// <summary>Inclusive.</summary>
    public DateTimeOffset? OccurredAfter { get; }

    /// <summary>Inclusive.</summary>
    public DateTimeOffset? OccurredBefore { get; }

    public int Page { get; }

    public int Size { get; }
}
