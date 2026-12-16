using Microsoft.Extensions.DependencyInjection;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Where the outbox tests meet the parts of the outbox that do not exist yet (plan 025 Q2, D32). B3 declared
/// <c>IOutbox</c> only; the dispatcher, the ledger's claim, the handler interface and the options are B5's to
/// shape. The tests call these members and never B5's types, so <strong>B5 binds this class</strong> — each body
/// to its own type — and leaves the tests exactly as they are. Until then every member that reaches B5's work
/// throws <see cref="NotImplementedException"/> with the message <c>B5</c>, the same refusal B3's stubs give.
/// </summary>
public static class OutboxBinding
{
    /// <summary>
    /// The outbox fixture host's configuration, the Java test's <c>@TestPropertySource</c>: no background loop
    /// (the tests dispatch), a lease no shorter than the interval, and a two-rung ladder with no backoff, so
    /// exhaustion is two dispatches. Section <c>Tcms:Outbox</c>; B5 binds <c>OutboxOptions</c> to it.
    /// </summary>
    public static IReadOnlyDictionary<string, string> HostSettings { get; } = new Dictionary<string, string>
    {
        ["Tcms:Outbox:Enabled"] = "false",
        ["Tcms:Outbox:Interval"] = "00:01:00",
        ["Tcms:Outbox:Lease"] = "00:01:00",
        ["Tcms:Outbox:MaxAttempts"] = "2",
        ["Tcms:Outbox:Backoff:0"] = "00:00:00",
    };

    /// <summary>
    /// Registers each test handler as a handler of its <see cref="IOutboxTestHandler.EventType"/>. B5: adapt each
    /// to <c>IOutboxHandler</c>, mapping the delivered message onto <see cref="DeliveredMessage"/>. Registers
    /// nothing until then, so the host still starts and the tests reach the members below.
    /// </summary>
    public static void AddHandlers(IServiceCollection services, IReadOnlyList<IOutboxTestHandler> handlers)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(handlers);
    }

    /// <summary>One dispatcher pass over <paramref name="scope"/>'s company; the number delivered.</summary>
    public static Task<int> DispatchDueAsync(IServiceProvider scope, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");

    /// <summary>The ledger's claim of row <paramref name="entryId"/> at <paramref name="now"/>: whether this caller got the lease.</summary>
    public static Task<bool> ClaimAsync(IServiceProvider scope, Guid entryId, DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B5");

    /// <summary>Every validation failure of <paramref name="settings"/> as outbox options; empty when they may start.</summary>
    public static IReadOnlyList<string> Validate(OutboxSettings settings) => throw new NotImplementedException("B5");

    /// <summary>The wait the options give after failed attempt <paramref name="attempt"/> (1-based).</summary>
    public static TimeSpan BackoffAfter(OutboxSettings settings, int attempt) => throw new NotImplementedException("B5");
}

/// <summary>The outbox options a test states, member for member with the Java <c>OutboxProperties</c>.</summary>
public sealed record OutboxSettings(
    bool Enabled, TimeSpan Interval, int BatchSize, TimeSpan Lease, int MaxAttempts, IReadOnlyList<TimeSpan> Backoff);

/// <summary>What a handler was given: the event, its company, and its payload as JSON text.</summary>
public sealed record DeliveredMessage(Guid CompanyId, string AggregateType, Guid? AggregateId, string EventType, string Payload);

/// <summary>A test's handler of one event type, adapted to B5's handler interface by <see cref="OutboxBinding.AddHandlers"/>.</summary>
public interface IOutboxTestHandler
{
    string EventType { get; }

    Task HandleAsync(DeliveredMessage message, CancellationToken cancellationToken);
}

/// <summary>Remembers what it was given and fails on demand — the Java <c>RecordingHandler</c>.</summary>
public sealed class RecordingOutboxHandler(string eventType) : IOutboxTestHandler
{
    private readonly List<DeliveredMessage> received = [];
    private InvalidOperationException? failure;

    public string EventType => eventType;

    public IReadOnlyList<DeliveredMessage> Received => received;

    public Task HandleAsync(DeliveredMessage message, CancellationToken cancellationToken)
    {
        if (failure is not null)
        {
            throw failure;
        }

        received.Add(message);
        return Task.CompletedTask;
    }

    public void FailWith(InvalidOperationException exception) => failure = exception;

    public void Reset()
    {
        received.Clear();
        failure = null;
    }
}

/// <summary>A second claimant of the same type — the fan-out two modules need (the Java <c>CountingHandler</c>).</summary>
public sealed class CountingOutboxHandler(string eventType) : IOutboxTestHandler
{
    public string EventType => eventType;

    public int Count { get; private set; }

    public Task HandleAsync(DeliveredMessage message, CancellationToken cancellationToken)
    {
        Count++;
        return Task.CompletedTask;
    }

    public void Reset() => Count = 0;
}

/// <summary>An event body: a record, so the column gets a JSON document rather than a type name.</summary>
public sealed record NotePayload(string Note);
