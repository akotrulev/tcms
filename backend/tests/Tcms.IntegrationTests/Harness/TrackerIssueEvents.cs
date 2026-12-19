namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The <c>integration.tracker_issue_created</c> payload, with the member names the producer writes (the Java
/// <c>TrackerIssueCreatedPayload</c>).
/// </summary>
public static class TrackerIssueEvents
{
    public const string Type = "integration.tracker_issue_created";

    public static CaseBody Created(FiledIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return new CaseBody()
            .With("eventId", issue.EventId)
            .With("companyId", issue.CompanyId)
            .With("projectId", issue.ProjectId)
            .With("executionId", issue.ExecutionId)
            .With("bindingId", issue.BindingId)
            .With("provider", issue.Provider)
            .With("externalId", "10042")
            .With("externalKey", issue.ExternalKey)
            .With("url", issue.Url)
            .With("createdBy", issue.CreatedBy);
    }
}

/// <summary>One issue a tracker reports as filed against an execution.</summary>
public sealed record FiledIssue(
    Guid EventId,
    Guid CompanyId,
    Guid ProjectId,
    Guid ExecutionId,
    Guid BindingId,
    string Provider,
    string ExternalKey,
    string Url,
    Guid CreatedBy);
