namespace Tcms.Tenancy;

/// <summary>The outbox until B5 ports it: every call fails loudly rather than dropping an event.</summary>
internal sealed class PendingOutbox : IOutbox
{
    public void Record<TPayload>(string aggregateType, Guid? aggregateId, string eventType, TPayload payload)
        where TPayload : notnull =>
        throw new NotImplementedException("B5");

    public Task RecordCoalescedAsync(string eventType, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");
}
