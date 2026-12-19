namespace Tcms.Tracker.Issues;

/// <summary>
/// <c>work.item_assigned</c> as this module writes it — the Java <c>IssueAssignedEvent</c>. The member names are the ones
/// <c>Tcms.Integration</c>'s <c>ItemAssignedPayload</c> reads; the assignee is an id, never a name frozen at assignment.
/// </summary>
/// <param name="EventId">Minted per occurrence: the consumer's idempotency key.</param>
internal sealed record IssueAssignedEvent(Guid EventId, Guid ItemId, string Title, Guid ProjectId, Guid AssigneeId)
{
    public const string AggregateType = "issue";
}
