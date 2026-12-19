namespace Tcms.Integration.Persistence;

/// <summary>The Java <c>TrackerIssueCreation</c>: one attempt, <c>PENDING</c> until the tracker answers.</summary>
public sealed partial class TrackerIssueCreation
{
    internal const string Pending = "PENDING";

    internal const string Created = "CREATED";

    internal const string Refused = "FAILED";

    internal static TrackerIssueCreation Begin(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid bindingId,
        Guid userId,
        Guid? executionId,
        string provider,
        string? idempotencyKey,
        DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            BindingId = bindingId,
            UserId = userId,
            ExecutionId = executionId,
            Status = Pending,
            Provider = provider,
            IdempotencyKey = idempotencyKey,
            CreatedAt = now.UtcDateTime,
        };

    internal void Succeeded(string externalId, string externalKey, string url, DateTimeOffset now)
    {
        Status = Created;
        ExternalId = externalId;
        ExternalKey = externalKey;
        Url = url;
        Error = null;
        CompletedAt = now.UtcDateTime;
    }

    /// <summary>
    /// Releases the key: nothing was filed, so a retry under it must be free to try again. Kept, it would meet
    /// <c>tracker_issue_creation_idempotency_idx</c> and answer a 500, as the Java does (plan 029 D25).
    /// </summary>
    internal void Failed(string redactedError, DateTimeOffset now)
    {
        Status = Refused;
        Error = redactedError;
        IdempotencyKey = null;
        CompletedAt = now.UtcDateTime;
    }
}
