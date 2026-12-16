using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy;

/// <summary>
/// The producer side of the outbox — the Java <c>Outbox</c> service. An event is a row added to the caller's own
/// <see cref="TcmsDbContext"/>, so it commits with the caller's write or not at all (plan 025 D6, D25): no window in
/// which the work happened and its notice was lost, none in which a notice went out for work that rolled back.
/// </summary>
/// <remarks>
/// The company is the scope's, never a parameter: the dispatcher opens a handler's scope from the row's
/// <c>company_id</c>, so a row filed under the wrong company would hand another client's context to a handler.
/// The payload is serialized here, once, with <see cref="TcmsJson.Options"/>; one that cannot be serialized fails
/// the producer loudly rather than recording an event that means nothing.
/// </remarks>
public sealed class Outbox(TcmsDbContext db, ICompanyContext companyContext, TimeProvider time, IIdGenerator ids) : IOutbox
{
    /// <summary>The aggregate type of a coalesced event, which stands for every change in the company.</summary>
    public const string CompanyAggregate = "company";

    public void Record<TPayload>(string aggregateType, Guid? aggregateId, string eventType, TPayload payload)
        where TPayload : notnull
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateType);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        var companyId = RequireCompany();
        Add(OutboxEntry.Pending(
            ids.NewId(), companyId, aggregateType, aggregateId, eventType, Serialize(eventType, payload), time.GetUtcNow()));
    }

    /// <remarks>
    /// "Unclaimed" is <c>attempts = 0</c>, not "still pending": a claimed row's handler may already have read the
    /// database before the caller's write commits, so it cannot stand for that write. Rows this unit of work already
    /// added count as well.
    /// </remarks>
    public async Task RecordCoalescedAsync(string eventType, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        var companyId = RequireCompany();
        var entries = db.Set<OutboxEntry>();
        if (entries.Local.Any(entry => IsUnclaimed(entry, eventType))
            || await entries.AnyAsync(
                entry => entry.EventType == eventType && entry.Status == OutboxStatus.Pending && entry.Attempts == 0,
                cancellationToken))
        {
            return;
        }

        Add(OutboxEntry.Pending(ids.NewId(), companyId, CompanyAggregate, null, eventType, "{}", time.GetUtcNow()));
    }

    private static bool IsUnclaimed(OutboxEntry entry, string eventType) =>
        entry.EventType == eventType && entry.Status == OutboxStatus.Pending && entry.Attempts == 0;

    private static string Serialize<TPayload>(string eventType, TPayload payload)
    {
        try
        {
            return JsonSerializer.Serialize(payload, TcmsJson.Options);
        }
        catch (NotSupportedException failure)
        {
            throw new InvalidOperationException($"The outbox payload for {eventType} cannot be serialized.", failure);
        }
    }

    private Guid RequireCompany() => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private void Add(OutboxEntry entry) => db.Set<OutboxEntry>().Add(entry);
}
