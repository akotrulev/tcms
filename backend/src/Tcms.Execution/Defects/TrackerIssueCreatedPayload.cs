namespace Tcms.Execution.Defects;

/// <summary>
/// <c>integration.tracker_issue_created</c> as this module reads it — the Java <c>TrackerIssueCreatedPayload</c>. The producer
/// (plan 029) declares its own: neither module may see the other's type, so the member names are a wire format.
/// </summary>
/// <param name="ExecutionId">Null when the issue was filed from nowhere in particular.</param>
/// <param name="Provider">In the payload because it is in the index the client's row and the backstop's must collide on.</param>
internal sealed record TrackerIssueCreatedPayload(
    Guid EventId,
    Guid CompanyId,
    Guid ProjectId,
    Guid? ExecutionId,
    Guid? BindingId,
    string Provider,
    string ExternalId,
    string ExternalKey,
    string Url,
    Guid? CreatedBy);
