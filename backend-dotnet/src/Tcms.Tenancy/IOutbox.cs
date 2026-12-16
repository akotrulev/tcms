namespace Tcms.Tenancy;

/// <summary>
/// Records a cross-module event in the caller's transaction, so the state change and the event announcing
/// it commit together — the Java <c>Outbox</c>, implemented by <see cref="Outbox"/>. Nothing is written until the
/// caller's unit of work saves; <see cref="OutboxDispatcher"/> delivers it afterwards.
/// </summary>
public interface IOutbox
{
    /// <param name="aggregateType">A stable lowercase noun — <c>run</c>, <c>case</c>.</param>
    /// <param name="aggregateId">The thing this is about, or null for a company-level event.</param>
    /// <param name="eventType">The dotted verb a handler claims by name.</param>
    /// <param name="payload">Serialized to the <c>JSONB</c> column. Never a credential.</param>
    void Record<TPayload>(string aggregateType, Guid? aggregateId, string eventType, TPayload payload)
        where TPayload : notnull;

    /// <summary>
    /// Records <paramref name="eventType"/> unless an unclaimed row for it already waits — a "this state
    /// moved" signal whose handler recomputes from scratch, so one delivery serves every producer.
    /// </summary>
    Task RecordCoalescedAsync(string eventType, CancellationToken cancellationToken);
}
