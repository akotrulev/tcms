using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Tenancy.Jobs;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy;

/// <summary>
/// Delivers the scope's company's due events one at a time: claim, hand to every handler of the type, settle — the
/// Java <c>OutboxDispatcher</c>. Resolved from a scope <see cref="CompanyJobScope"/> set to one company.
/// </summary>
/// <remarks>
/// <para><strong>Three transactions per event, and none of them contains the handler.</strong> The claim is one
/// (<see cref="OutboxLedger.ClaimAsync"/>), the handler runs in its own scope and transactions, and the settle is
/// another. One transaction around everything would discard the failure it was meant to record; a lock held across
/// the handler would hold a connection for somebody else's network call. The lease replaces the long lock, and the
/// price is at-least-once delivery, which <see cref="IOutboxHandler{TEvent}"/> carries as its contract.</para>
/// <para>So it refuses to run inside a transaction: every property above would dissolve into it, invisibly.</para>
/// <para>A handler's scope is opened from the row's own <c>company_id</c>, not inherited. That is the scope's
/// company by construction under RLS, and asserted anyway: the day they differ is the day one client's handler
/// writes into another's tables.</para>
/// </remarks>
public sealed partial class OutboxDispatcher
{
    private readonly TcmsDbContext db;
    private readonly ICompanyContext companyContext;
    private readonly OutboxLedger ledger;
    private readonly OutboxOptions options;
    private readonly TimeProvider time;
    private readonly CompanyJobScope jobs;
    private readonly ILogger<OutboxDispatcher> logger;
    private readonly ILookup<string, OutboxHandlerRegistration> handlers;

    public OutboxDispatcher(
        TcmsDbContext db,
        ICompanyContext companyContext,
        OutboxLedger ledger,
        IOptions<OutboxOptions> options,
        TimeProvider time,
        CompanyJobScope jobs,
        IEnumerable<OutboxHandlerRegistration> handlers,
        ILogger<OutboxDispatcher> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        this.db = db;
        this.companyContext = companyContext;
        this.ledger = ledger;
        this.options = options.Value;
        this.time = time;
        this.jobs = jobs;
        this.handlers = handlers.ToLookup(handler => handler.EventType, StringComparer.Ordinal);
        this.logger = logger;
    }

    /// <summary>Delivers up to <see cref="OutboxOptions.BatchSize"/> due events; the number delivered.</summary>
    /// <exception cref="InvalidOperationException">A transaction is open on the scope's context.</exception>
    /// <exception cref="CompanyContextMissingException">The scope has no company.</exception>
    public async Task<int> DispatchDueAsync(CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is not null || Transaction.Current is not null)
        {
            throw new InvalidOperationException(
                "OutboxDispatcher.DispatchDueAsync must not run inside a transaction — the claim, the handler and the settle are deliberately three separate ones. See the class comment.");
        }

        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var now = time.GetUtcNow().UtcDateTime;
        var due = await db.Set<OutboxEntry>()
            .AsNoTracking()
            .Where(entry => entry.Status == OutboxStatus.Pending && entry.NextAttemptAt <= now)
            .OrderBy(entry => entry.NextAttemptAt)
            .ThenBy(entry => entry.CreatedAt)
            .ThenBy(entry => entry.Id)
            .Select(entry => entry.Id)
            .Take(options.BatchSize)
            .ToListAsync(cancellationToken);

        var delivered = 0;
        foreach (var entryId in due)
        {
            if (await DeliverAsync(companyId, entryId, cancellationToken))
            {
                delivered++;
            }
        }

        return delivered;
    }

    private async Task<bool> DeliverAsync(Guid companyId, Guid entryId, CancellationToken cancellationToken)
    {
        var message = await ledger.ClaimAsync(entryId, time.GetUtcNow(), cancellationToken);
        if (message is null)
        {
            return false;
        }

        var refusal = Refusal(companyId, entryId, message);
        if (refusal is not null)
        {
            await ledger.DeadAsync(entryId, refusal, cancellationToken);
            return false;
        }

        var claimants = handlers[message.EventType].ToList();
        var payloads = ReadPayloads(entryId, message, claimants);
        if (payloads is null)
        {
            await ledger.DeadAsync(entryId, $"The payload of '{message.EventType}' does not read as every handler's event type.", cancellationToken);
            return false;
        }

        var failure = await HandleAsync(message, claimants, payloads, cancellationToken);
        if (failure is not null)
        {
            await ledger.FailedAsync(entryId, time.GetUtcNow(), Describe(failure), cancellationToken);
            LogDeliveryFailed(failure, entryId, message.EventType);
            return false;
        }

        await ledger.SucceededAsync(entryId, cancellationToken);
        return true;
    }

    private string? Refusal(Guid companyId, Guid entryId, OutboxMessage message)
    {
        if (message.CompanyId != companyId)
        {
            LogCrossedCompanies(entryId, message.CompanyId, companyId);
            return $"Event belongs to company {message.CompanyId} but was claimed under {companyId}";
        }

        if (!handlers.Contains(message.EventType))
        {
            LogNoHandler(message.EventType, entryId);
            return $"No handler claims the event type '{message.EventType}'";
        }

        return null;
    }

    private object[]? ReadPayloads(Guid entryId, OutboxMessage message, IReadOnlyList<OutboxHandlerRegistration> claimants)
    {
        var payloads = new object[claimants.Count];
        for (var index = 0; index < claimants.Count; index++)
        {
            try
            {
                payloads[index] = claimants[index].ReadPayload(message.Payload);
            }
            catch (JsonException failure)
            {
                LogUnreadablePayload(failure, entryId, message.EventType, claimants[index].HandlerType.Name);
                return null;
            }
        }

        return payloads;
    }

    /// <summary>Every handler of the type in one scope for the message's company; the first exception ends the attempt.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A handler's failure is data: it is recorded on the row and retried. Any exception type a module throws must land there rather than abort the company's batch. Shutdown is rethrown first.")]
    private async Task<Exception?> HandleAsync(
        OutboxMessage message, IReadOnlyList<OutboxHandlerRegistration> claimants, object[] payloads, CancellationToken cancellationToken)
    {
        try
        {
            await jobs.RunInCompanyAsync(
                message.CompanyId,
                async (services, token) =>
                {
                    for (var index = 0; index < claimants.Count; index++)
                    {
                        await claimants[index].InvokeAsync(services, message, payloads[index], token);
                    }
                },
                cancellationToken);
            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            return failure;
        }
    }

    /// <summary>The type as well as the text: a bare message on a null-reference failure says nothing.</summary>
    private static string Describe(Exception failure) => $"{failure.GetType().Name}: {failure.Message}";

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox delivery failed for entry {EntryId} ({EventType}); it will be retried")]
    private partial void LogDeliveryFailed(Exception failure, Guid entryId, string eventType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox entry {EntryId} crossed a company boundary: row {RowCompanyId} claimed under {ScopeCompanyId}")]
    private partial void LogCrossedCompanies(Guid entryId, Guid rowCompanyId, Guid scopeCompanyId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No outbox handler for event type '{EventType}'; entry {EntryId} is DEAD. This is what a deployment with the consuming module disabled looks like")]
    private partial void LogNoHandler(string eventType, Guid entryId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox entry {EntryId} ({EventType}) is DEAD: its payload does not read as {HandlerType}'s event type")]
    private partial void LogUnreadablePayload(Exception failure, Guid entryId, string eventType, string handlerType);
}
