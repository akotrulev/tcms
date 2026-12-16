namespace Tcms.Tenancy;

/// <summary>
/// Handles one event type, registered by the consuming module with
/// <see cref="TenancyServiceCollectionExtensions.AddOutboxHandler{TEvent, THandler}"/> — the Java <c>OutboxHandler</c>.
/// <typeparamref name="TEvent"/> is the consumer's own reading of the payload: a module may not reference the
/// producer's types (plan 025 D8), so only a string and a JSON document cross.
/// </summary>
/// <remarks>
/// <para><strong>Must be idempotent.</strong> Delivery is at least once: a handler that outlives the lease, or that
/// succeeded before the settle was lost, runs again. Several handlers of one type is normal (fan-out); they share one
/// row, so the first exception ends the attempt and the retry re-runs every one of them.</para>
/// <para>Runs in its own DI scope, opened for <see cref="OutboxMessage.CompanyId"/>, outside every outbox
/// transaction: its exception is recorded on the row by a transaction of its own.</para>
/// </remarks>
public interface IOutboxHandler<in TEvent>
    where TEvent : notnull
{
    Task HandleAsync(OutboxMessage message, TEvent payload, CancellationToken cancellationToken);
}
