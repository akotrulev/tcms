namespace Tcms.Tenancy;

/// <summary>
/// The event types two modules exchange through the outbox — the Java <c>OutboxEvents</c>. A type is a wire
/// format matched by string (<c>outbox.event_type</c>), so renaming one is a data migration. The producer records
/// it and the consumer registers a handler for it, and neither may reference the other's code (plan 025 D8): this
/// file is where both read the same string.
/// </summary>
public static class OutboxEvents
{
    public const string ResultsChanged = "execution.results_changed";
    public const string DocLinksChanged = "documentation.links_changed";
    public const string RunCompleted = "execution.run_completed";
    public const string ItemAssigned = "work.item_assigned";
    public const string ReviewRequested = "review.requested";
    public const string ReviewEndorsed = "review.endorsed";
    public const string ReviewChangesRequested = "review.changes_requested";
    public const string ReviewApproved = "review.approved";
    public const string TrackerIssueCreated = "integration.tracker_issue_created";
    public const string IssuesChanged = "tracker.issues_changed";
    public const string ProposalAccepted = "repository.proposal_accepted";
    public const string PullRequestChanged = "integration.pull_request_changed";

    /// <summary>Issues of a project wait to be sorted. Aggregate <c>project</c>, payload <c>{projectId}</c>.</summary>
    public const string IssueSortRequested = "tracker.issue_sort_requested";

    /// <summary>A sorting run ended <c>DONE</c>. Aggregate <c>project</c>, payload <c>{projectId}</c>.</summary>
    public const string IssuesSorted = "assist.issues_sorted";
}
