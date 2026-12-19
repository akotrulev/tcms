namespace Tcms.Integration.Tracker;

/// <summary>
/// The <c>integration.tracker_issue_created</c> payload. <c>execution</c>'s backstop reads it by these member names, the Java's.
/// </summary>
internal sealed record TrackerIssueCreatedEvent(
    Guid EventId,
    Guid CompanyId,
    Guid ProjectId,
    Guid? ExecutionId,
    Guid BindingId,
    string Provider,
    string ExternalId,
    string ExternalKey,
    string Url,
    Guid CreatedBy);
