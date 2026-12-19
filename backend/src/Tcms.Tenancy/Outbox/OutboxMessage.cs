namespace Tcms.Tenancy;

/// <summary>
/// The envelope a handler receives — the Java <c>OutboxMessage</c>. The row's id, status and attempts are the
/// dispatcher's business, not the handler's. <see cref="Payload"/> is the JSON document as recorded; the handler
/// is also given it read into its own event type (<see cref="IOutboxHandler{TEvent}"/>).
/// </summary>
public sealed record OutboxMessage(Guid CompanyId, string AggregateType, Guid? AggregateId, string EventType, string Payload)
    : ICompanyScopedEvent;
