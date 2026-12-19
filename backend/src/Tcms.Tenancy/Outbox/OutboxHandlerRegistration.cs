using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;

namespace Tcms.Tenancy;

/// <summary>
/// One handler of one event type, as <see cref="OutboxDispatcher"/> finds it — what
/// <see cref="TenancyServiceCollectionExtensions.AddOutboxHandler{TEvent, THandler}"/> registers. Reading the payload
/// is a step of its own, so an unreadable payload parks the row <c>DEAD</c> instead of retrying it.
/// </summary>
public abstract class OutboxHandlerRegistration
{
    private protected OutboxHandlerRegistration(string eventType, Type handlerType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        EventType = eventType;
        HandlerType = handlerType;
    }

    public string EventType { get; }

    /// <summary>For the log and <c>last_error</c>.</summary>
    public Type HandlerType { get; }

    /// <summary>The payload in the handler's event type.</summary>
    /// <exception cref="JsonException">The document does not read as that type.</exception>
    internal abstract object ReadPayload(string payload);

    internal abstract Task InvokeAsync(IServiceProvider services, OutboxMessage message, object payload, CancellationToken cancellationToken);
}

/// <inheritdoc />
internal sealed class OutboxHandlerRegistration<TEvent>(
    string eventType, Type handlerType, Func<IServiceProvider, IOutboxHandler<TEvent>> resolve)
    : OutboxHandlerRegistration(eventType, handlerType)
    where TEvent : notnull
{
    internal override object ReadPayload(string payload) =>
        JsonSerializer.Deserialize<TEvent>(payload, TcmsJson.Options) ?? throw new JsonException("The payload is JSON null.");

    internal override Task InvokeAsync(IServiceProvider services, OutboxMessage message, object payload, CancellationToken cancellationToken) =>
        resolve(services).HandleAsync(message, (TEvent)payload, cancellationToken);
}
